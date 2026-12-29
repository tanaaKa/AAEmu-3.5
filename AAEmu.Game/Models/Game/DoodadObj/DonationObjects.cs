using System.Runtime.CompilerServices;

using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;

using MySql.Data.MySqlClient;

using NLog;

namespace AAEmu.Game.Models.Game.DoodadObj;

/// <summary>
/// Objects of the world that players build up with donations, together with the objects they switch on and off.
/// Their progress outlives a restart, which other objects from the spawn files don't need.
/// </summary>
public class DonationObjects : Singleton<DonationObjects>
{
    /// <summary>The place tells objects of the same kind apart because their ids are new after each start</summary>
    internal readonly record struct Place(uint TemplateId, int X, int Y);

    internal readonly record struct State(uint Phase, int Progress, DateTime PhaseTime);

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private readonly Lock _lock = new();
    private readonly Dictionary<Place, State> _states = [];
    private readonly HashSet<Place> _changed = [];
    private readonly Dictionary<uint, uint> _phases = [];
    private readonly ConditionalWeakTable<WorldInstance, Dictionary<uint, uint>> _orders = [];
    private HashSet<uint> _builtUp = [];
    private HashSet<uint> _kept = [];
    private HashSet<uint> _tracked = [];

    /// <summary>
    /// Sets the kinds of objects to look after
    /// </summary>
    /// <param name="builtUp">Template ids of objects that take donations</param>
    /// <param name="switching">Template ids of objects that switch others</param>
    /// <param name="switched">Template ids of objects that are switched by others, by the template id of the switching one</param>
    internal void SetKinds(HashSet<uint> builtUp, HashSet<uint> switching, ILookup<uint, uint> switched)
    {
        _builtUp = builtUp;
        _kept = [.. builtUp, .. builtUp.SelectMany(templateId => switched[templateId])];
        _tracked = [.. _kept, .. switching, .. switched.SelectMany(targets => targets)];
    }

    public bool Includes(uint templateId) => _tracked.Contains(templateId);

    /// <summary>
    /// Whether players build up this kind of object. Using it neither removes it nor starts its phase again.
    /// </summary>
    public bool IsBuiltUp(uint templateId) => _builtUp.Contains(templateId);

    private static Place PlaceOf(Doodad doodad) => new(doodad.TemplateId,
        (int)MathF.Round(doodad.Transform.World.Position.X), (int)MathF.Round(doodad.Transform.World.Position.Y));

    /// <summary>
    /// Starts the first phase of an object that the world just made, or the one it was in before the restart
    /// </summary>
    public void Start(Doodad doodad)
    {
        State state = default;
        uint order = 0;
        lock (_lock)
        {
            if (_kept.Contains(doodad.TemplateId) && IsInMainWorld(doodad))
                _states.TryGetValue(PlaceOf(doodad), out state);
            if (_orders.TryGetValue(doodad.ParentWorld, out var orders))
                orders.TryGetValue(doodad.TemplateId, out order);
        }

        if (state.Phase > 0 && doodad.Template.FuncGroups.Exists(group => group.Id == state.Phase))
        {
            doodad.FuncGroupId = state.Phase;
            doodad.Data = state.Progress;
            doodad.PhaseTime = state.PhaseTime;
            doodad.OverridePhaseTime = state.PhaseTime;
        }

        doodad.InitDoodad();
        // Only the timer of the restored phase started in the past
        doodad.OverridePhaseTime = DateTime.MinValue;

        // The object that switches this one may have been there first
        if (state.Phase == 0 && order > 0 && doodad.FuncGroupId != order)
            doodad.SwitchPhase(null, order);
    }

    /// <summary>
    /// Notes the phase and the donations of an object for the next save
    /// </summary>
    public void Remember(Doodad doodad)
    {
        if (!_kept.Contains(doodad.TemplateId) || doodad.IsPersistent || doodad.Spawner == null || !IsInMainWorld(doodad))
            return;

        var place = PlaceOf(doodad);
        var state = new State(doodad.FuncGroupId, doodad.Data, doodad.PhaseTime);
        lock (_lock)
        {
            _phases[place.TemplateId] = state.Phase;
            if (_states.TryGetValue(place, out var known) ? known == state : state.Progress == 0 && doodad.IsGroupKindStart(state.Phase))
                return;

            _states[place] = state;
            _changed.Add(place);
        }
    }

    /// <summary>
    /// Moves all objects of a kind in the same world to a phase
    /// </summary>
    internal void Switch(BaseUnit caster, Doodad owner, uint templateId, uint phase)
    {
        lock (_lock)
            _orders.GetOrCreateValue(owner.ParentWorld)[templateId] = phase;

        foreach (var target in owner.ParentWorld.GetAllDoodads())
        {
            if (target.TemplateId == templateId && target != owner && target.FuncGroupId != phase)
                target.SwitchPhase(caster, phase);
        }
    }

    /// <summary>
    /// The phase an object of the main world is in
    /// </summary>
    /// <returns>0 for kinds that take no donations</returns>
    public uint GetPhase(uint templateId)
    {
        lock (_lock)
            return _phases.GetValueOrDefault(templateId);
    }

    private static bool IsInMainWorld(Doodad doodad) => doodad.ParentWorld?.Id == WorldManager.DefaultInstanceId;

    public void Load()
    {
        lock (_lock)
        {
            _states.Clear();
            _changed.Clear();
            try
            {
                using var connection = MySQL.CreateConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT * FROM donation_objects";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    _states[new Place(reader.GetUInt32("template_id"), reader.GetInt32("x"), reader.GetInt32("y"))] =
                        new State(reader.GetUInt32("phase"), reader.GetInt32("progress"), DateTime.SpecifyKind(reader.GetDateTime("phase_time"), DateTimeKind.Utc));
                }
            }
            catch (Exception e)
            {
                Logger.Error(e, "The progress of donation objects could not be loaded, they start from the beginning");
            }
        }

        Logger.Info($"Loaded the progress of {_states.Count} donation objects");
    }

    /// <summary>
    /// Writes what changed since the last save
    /// </summary>
    /// <returns>The number of objects written</returns>
    public int Save(MySqlConnection connection, MySqlTransaction transaction)
    {
        lock (_lock)
        {
            var written = 0;
            try
            {
                foreach (var place in _changed)
                {
                    var state = _states[place];
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = "REPLACE INTO `donation_objects` (`template_id`,`x`,`y`,`phase`,`progress`,`phase_time`) VALUES (@template_id,@x,@y,@phase,@progress,@phase_time)";
                    command.Parameters.AddWithValue("@template_id", place.TemplateId);
                    command.Parameters.AddWithValue("@x", place.X);
                    command.Parameters.AddWithValue("@y", place.Y);
                    command.Parameters.AddWithValue("@phase", state.Phase);
                    command.Parameters.AddWithValue("@progress", state.Progress);
                    command.Parameters.AddWithValue("@phase_time", state.PhaseTime);
                    command.ExecuteNonQuery();
                    written++;
                }

                _changed.Clear();
            }
            catch (MySqlException e)
            {
                Logger.Error(e, "The progress of donation objects could not be saved");
            }

            return written;
        }
    }
}
