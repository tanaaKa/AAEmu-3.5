using System.Diagnostics;
using System.Runtime.InteropServices;

using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Tasks;
using AAEmu.Game.Models.Tasks.SaveTask;
using AAEmu.Game.Models.Game.DoodadObj;

using MySql.Data.MySqlClient;

using NLog;

namespace AAEmu.Game.Core.Managers;

public class SaveManager(
    ITaskManager taskManager,
    IHousingManager housingManager,
    IMailManager mailManager,
    IItemManager itemManager,
    IAuctionManager auctionManager,
    ICrimeManager crimeManager,
    IWorldManager worldManager,
    IShipyardManager shipyardManager) : Singleton<SaveManager>, ISaveManager
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private double Delay = 1;
    private bool _enabled = false;
    private volatile bool _isSaving = false;
    internal Lock SaveLock { get; } = new();
    private SaveTickStartTask saveTask;
    private int _saveSoon;
    private PosixSignalRegistration _windowClosing;
    private static readonly TimeSpan s_saveSoonDelay = TimeSpan.FromSeconds(10);
    public ShutdownTask ShutdownTask { get; set; } = null;

    public void Initialize()
    {
        Logger.Info("Initialising Save Manager...");
        _enabled = true;
        Delay = AppConfiguration.Instance.World.AutoSaveInterval;
        SaveTickStart();
        // Closing the console window ends the server without its normal shutdown, Windows allows a few seconds
        _windowClosing ??= PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => SaveTick());
    }

    public async System.Threading.Tasks.Task StopAsync()
    {
        _enabled = false;
        if (saveTask == null)
        {
            return;
        }
        var result = await saveTask.CancelAsync();
        if (result)
        {
            saveTask = null;
        }
        // Do one final save here, after one that is still running
        SpinWait.SpinUntil(() => !_isSaving, TimeSpan.FromSeconds(20));
        DoSave();
    }

    public void SaveTickStart()
    {
        // Logger.Warn("SaveTickStart: Started");
        saveTask = new SaveTickStartTask();
        taskManager.Schedule(saveTask, TimeSpan.FromMinutes(Delay), TimeSpan.FromMinutes(Delay));
    }

    /// <summary>
    /// Saves everything shortly after a player left. The character is stored at once with its quests,
    /// and a server that stops before the next regular save would bring back the items those quests took.
    /// </summary>
    public void SaveSoon()
    {
        if (!_enabled || Interlocked.Exchange(ref _saveSoon, 1) == 1)
            return;
        taskManager.Schedule(new SaveTickStartTask(), s_saveSoonDelay);
    }

    public bool DoSave()
    {
        if (_isSaving)
            return false;

        // A save started inside a money operation on the same thread must hand the write
        // back to that operation's own commit; taking the gate here would deadlock.
        var saveScope = PersistenceSaveScope.TryEnter();
        if (saveScope == null)
            return false;

        using (saveScope)
            return SaveCore(saveScope);
    }

    /// <param name="saveScope">Keeps mails and bids waiting, let go as soon as everything is taken from memory</param>
    private bool SaveCore(PersistenceSaveScope saveScope)
    {
        var saved = false;
        lock (SaveLock)
        {
            _isSaving = true;
            var stopWatch = new Stopwatch();
            stopWatch.Start();
            var parts = new List<(string Name, double Ms)>();
            var written = 0;

            void EndPart(string name)
            {
                parts.Add((name, stopWatch.Elapsed.TotalMilliseconds - parts.Sum(part => part.Ms)));
            }

            try
            {
                // Save stuff
                Logger.Debug("Saving DB ...");
                using (var connection = MySQL.CreateConnection())
                {
                    using (var transaction = connection.BeginTransaction())
                    {
                        EndPart("connecting");

                        // Houses
                        var savedHouses = housingManager.Save(connection, transaction);
                        EndPart("houses");
                        // Mail
                        var savedMails = mailManager.Save(connection, transaction);
                        EndPart("mails");
                        // Items
                        var saveItems = itemManager.Save(connection, transaction);
                        EndPart("items");
                        // Auction House
                        var savedAuctionHouse = auctionManager.Save(connection, transaction);
                        EndPart("auctions");
                        // Crimes
                        var savedCrimes = crimeManager.Save(connection, transaction);
                        EndPart("crimes");
                        // Shipyards
                        var savedShipyards = shipyardManager.Save(connection, transaction);
                        EndPart("shipyards");
                        // Guild levels
                        if (ExpeditionManager.TryGetInstance(out var expeditions))
                            expeditions.SaveProgress(connection, transaction);
                        EndPart("guild levels");
                        // Community centers
                        var savedCenters = DonationObjects.Instance.Save(connection, transaction) + ResidentManager.Instance.Save(connection, transaction);
                        EndPart("community centers");

                        // Slaves
                        var savedSlaves = 0;
                        foreach (var worldInstance in worldManager.GetWorlds())
                        {
                            foreach (var slave in worldInstance.GetAllSlaves())
                            {
                                if (slave.Save(connection, transaction))
                                    savedSlaves++;
                            }
                        }

                        EndPart("vehicles");

                        // Characters
                        var characters = worldManager.GetAllCharacters().ToList();
                        var savedCharacters = 0;
                        using var batch = MySqlBatch.Start();
                        foreach (var c in characters)
                        {
                            if (c.Save(connection, transaction))
                                savedCharacters++;
                            else
                                Logger.Error($"Failed to get save data for character {c.Id} - {c.Name}");
                        }

                        batch.Dispose();
                        saveScope.Dispose();
                        EndPart("gathering characters");

                        if (!SendCharacters(connection, transaction, batch))
                            savedCharacters = SaveOneByOne(connection, transaction, characters);
                        EndPart("characters");

                        var totalCommits = 0;
                        totalCommits += savedHouses.Item1 + savedHouses.Item2;
                        totalCommits += savedMails.Item1 + savedMails.Item2;
                        totalCommits += saveItems.Item1 + saveItems.Item2 + saveItems.Item3;
                        totalCommits += savedAuctionHouse.Item1 + savedAuctionHouse.Item2;
                        totalCommits += savedCrimes.Item1 + savedCrimes.Item2;
                        totalCommits += savedCharacters;
                        totalCommits += savedSlaves;
                        totalCommits += savedShipyards;
                        totalCommits += savedCenters;
                        written = totalCommits;

                        if (totalCommits <= 0)
                        {
                            Logger.Debug("No data to update ...");
                            saved = true;
                        }
                        else
                        {
                            try
                            {
                                transaction.Commit();
                                batch.Committed();
                                EndPart("commit");

                                if (savedHouses.Item1 + savedHouses.Item2 > 0)
                                    Logger.Debug($"Updated {savedHouses.Item1} and deleted {savedHouses.Item2} houses ...");
                                if (savedMails.Item1 + savedMails.Item2 > 0)
                                    Logger.Debug($"Updated {savedMails.Item1} and deleted {savedMails.Item2} mails ...");
                                if (saveItems.Item1 + saveItems.Item2 > 0)
                                    Logger.Debug($"Updated {saveItems.Item1} and deleted {saveItems.Item2} items in {saveItems.Item3} containers ...");
                                if (saveItems.Item3 > 0)
                                    Logger.Debug($"Updated {saveItems.Item3} item containers ...");
                                if (savedAuctionHouse.Item1 + savedAuctionHouse.Item2 > 0)
                                    Logger.Debug($"Updated {savedAuctionHouse.Item1} and deleted {savedAuctionHouse.Item2} auction items ...");
                                if (savedCrimes.Item1 + savedCrimes.Item2 > 0)
                                    Logger.Debug($"Updated {savedCrimes.Item1} and deleted {savedCrimes.Item2} crime events ...");
                                if (savedCharacters > 0)
                                    Logger.Debug($"Updated {savedCharacters} characters ...");
                                if (savedSlaves > 0)
                                    Logger.Debug($"Updated {savedSlaves} slaves ...");
                                if (savedShipyards > 0)
                                    Logger.Debug($"Updated {savedShipyards} shipyards ...");

                                saved = true;
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e);
                                try
                                {
                                    transaction.Rollback();
                                }
                                catch (Exception eRollback)
                                {
                                    Logger.Error(eRollback);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error(e, "DoSave Exception\n");
            }
            if (!saved)
                itemManager.UndoSave();
            stopWatch.Stop();
            Logger.Info(Describe(stopWatch.Elapsed, written, parts));
        }
        _isSaving = false;
        return saved;
    }

    /// <summary>
    /// Sends the gathered rows of all characters
    /// </summary>
    /// <returns>False when the database refused something, nothing of it is written then</returns>
    private static bool SendCharacters(MySqlConnection connection, MySqlTransaction transaction, MySqlBatch batch)
    {
        const string Savepoint = "characters_save";
        batch.SendDeletes(connection, transaction);
        Execute(connection, transaction, $"SAVEPOINT {Savepoint}");
        try
        {
            batch.Send(connection, transaction);
            Execute(connection, transaction, $"RELEASE SAVEPOINT {Savepoint}");
            return true;
        }
        catch (MySqlException e)
        {
            Logger.Error(e, "Failed to save all characters together, saving them one by one");
            Execute(connection, transaction, $"ROLLBACK TO SAVEPOINT {Savepoint}");
            return false;
        }
    }

    /// <summary>
    /// The slow way, in which a character the database refuses does not keep the others from being saved
    /// </summary>
    private static int SaveOneByOne(MySqlConnection connection, MySqlTransaction transaction, List<Character> characters)
    {
        var saved = 0;
        foreach (var character in characters)
        {
            if (character.Save(connection, transaction))
                saved++;
            else
                Logger.Error($"Failed to save character {character.Id} - {character.Name}");
        }

        return saved;
    }

    private static void Execute(MySqlConnection connection, MySqlTransaction transaction, string text)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = text;
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// The line for the log, with the slowest parts first
    /// </summary>
    public static string Describe(TimeSpan took, int written, IEnumerable<(string Name, double Ms)> parts)
    {
        var slowest = parts.Where(part => part.Ms >= 1).OrderByDescending(part => part.Ms).Take(4)
            .Select(part => FormattableString.Invariant($"{part.Name} {part.Ms:F0} ms")).ToList();
        return FormattableString.Invariant($"Saving {written} changes took {took.TotalMilliseconds:F0} ms")
               + (slowest.Count == 0 ? "" : $", {string.Join(", ", slowest)}");
    }

    public void SaveTick()
    {
        Interlocked.Exchange(ref _saveSoon, 0);
        if (!_enabled)
        {
            Logger.Warn("Auto-Saving disabled, skipping ...");
            return;
        }
        DoSave();
    }

    public void SetAutoSaveInterval()
    {
        Delay = AppConfiguration.Instance.World.AutoSaveInterval;
    }
}
