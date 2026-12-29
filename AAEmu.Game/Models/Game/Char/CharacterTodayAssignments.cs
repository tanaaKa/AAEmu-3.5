using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.Game.Models.Game.Quests.Static;

using MySql.Data.MySqlClient;

using NLog;

namespace AAEmu.Game.Models.Game.Char;

/// <summary>
/// Merit quests of a character for one day. The day begins at the same moment as that of the other daily quests.
/// </summary>
public class CharacterTodayAssignments(Character owner)
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private sealed class Entry
    {
        public uint StepId { get; init; }
        public uint GroupId { get; init; }
        public uint QuestId { get; init; }
        public TodayAssignmentState State { get; set; }
    }

    private readonly Lock _lock = new();
    private readonly Dictionary<uint, Entry> _entries = [];
    private DateTime _day = DateTime.UtcNow.Date;

    private Character Owner { get; } = owner;

    public int CompletedCount
    {
        get
        {
            lock (_lock)
                return _entries.Values.Count(entry => entry.State == TodayAssignmentState.Done);
        }
    }

    public TodayAssignmentState GetState(uint stepId)
    {
        lock (_lock)
            return _entries.TryGetValue(stepId, out var entry) ? entry.State : TodayAssignmentState.Locked;
    }

    /// <summary>
    /// The quest that the character has or gets for this step, 0 when the step is locked
    /// </summary>
    public uint GetQuest(uint stepId)
    {
        lock (_lock)
            return _entries.TryGetValue(stepId, out var entry) ? entry.QuestId : 0;
    }

    /// <summary>
    /// Handles a click on a merit quest
    /// </summary>
    public void Handle(uint realStep, TodayAssignmentRequest request)
    {
        ResetIfNewDay(DateTime.UtcNow);

        var step = TodayQuestGameData.Instance.GetByRealStep(realStep);
        if (step == null)
        {
            Logger.Debug($"{Owner.Name} ({Owner.Id}) asked for step {realStep}, which is not one of the merit quests");
            return;
        }

        switch (request)
        {
            case TodayAssignmentRequest.Unlock:
                Unlock(step);
                break;
            case TodayAssignmentRequest.Accept:
                Accept(step);
                break;
            default:
                Logger.Warn($"{Owner.Name} ({Owner.Id}) sent the unknown request {request} for merit quest {realStep}");
                break;
        }
    }

    private void Unlock(TodayQuestStep step)
    {
        if (!UnitRequirementsGameData.Instance.CanUnlockTodayQuest(step, Owner))
            return;

        var needsItem = step.ItemId != 0 && step.ItemCount > 0;
        if (needsItem && !Owner.Inventory.CheckItems(SlotType.Inventory, step.ItemId, step.ItemCount))
        {
            Owner.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return;
        }

        Entry entry;
        lock (_lock)
        {
            if (_entries.ContainsKey(step.Id))
                return;

            // The same quest can belong to several steps
            var picked = TodayAssignmentRules.Pick(step, group => UnitRequirementsGameData.Instance.CanGetTodayQuest(group, Owner),
                questId => CanStart(questId) && _entries.Values.All(other => other.QuestId != questId), Random.Shared.Next);
            if (picked is not { } quest)
            {
                Logger.Warn($"No merit quest of step {step.Id} fits {Owner.Name} ({Owner.Id}), level {Owner.Level}");
                Owner.SendMessage("There is no Merit Quest of this kind for you today.");
                return;
            }

            // The entry stays locked until the item is paid, so a second click finds it and pays nothing
            entry = new Entry { StepId = step.Id, GroupId = quest.Group, QuestId = quest.Quest, State = TodayAssignmentState.Locked };
            _entries.Add(step.Id, entry);
        }

        if (needsItem && Owner.Inventory.ConsumeItem([SlotType.Inventory], ItemTaskType.TodayAssignmentUnlock, step.ItemId, step.ItemCount, null) < step.ItemCount)
        {
            lock (_lock)
                _entries.Remove(step.Id);
            Owner.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return;
        }

        SetState(entry, TodayAssignmentState.Ready);
        SendState(entry, false);
    }

    private void Accept(TodayQuestStep step)
    {
        Entry entry;
        lock (_lock)
        {
            if (!_entries.TryGetValue(step.Id, out entry) || entry.State != TodayAssignmentState.Ready)
                return;
            // A quest can be finished at the moment it starts
            entry.State = TodayAssignmentState.Progress;
        }

        if (!Owner.Quests.AddQuest(entry.QuestId))
        {
            Logger.Warn($"Merit quest {entry.QuestId} of step {step.Id} cannot be started by {Owner.Name} ({Owner.Id})");
            SetState(entry, TodayAssignmentState.Ready);
        }

        SendState(entry, false);
    }

    private bool CanStart(uint questId)
    {
        // A few quests have no task at all and would be finished at once
        return QuestManager.Instance.GetTemplate(questId) is { } template && template.GetComponents(QuestComponentKind.Progress).Length > 0 &&
               !Owner.Quests.HasQuest(questId) && !Owner.Quests.HasQuestCompleted(questId);
    }

    public void OnQuestCompleted(uint questId)
    {
        ResetIfNewDay(DateTime.UtcNow);

        Entry entry;
        int completed;
        lock (_lock)
        {
            entry = Find(questId, TodayAssignmentState.Progress);
            if (entry == null)
                return;
            entry.State = TodayAssignmentState.Done;
            completed = CompletedCount;
        }

        SendState(entry, false);
        foreach (var reward in TodayQuestGameData.Instance.GetRewards(Owner.Level, completed))
            SendReward(completed, reward);
    }

    /// <summary>
    /// A merit quest that the player gives up can be accepted again on the same day, it is the same one and costs nothing
    /// </summary>
    public void OnQuestDropped(uint questId)
    {
        Entry entry;
        lock (_lock)
        {
            entry = Find(questId, TodayAssignmentState.Progress);
            if (entry == null)
                return;
            entry.State = TodayAssignmentState.Ready;
        }

        SendState(entry, false);
    }

    private void SendReward(int completed, TodayQuestReward reward)
    {
        var name = LocalizationManager.Instance.Get("items", "name", reward.ItemId, ItemManager.Instance.GetTemplate(reward.ItemId)?.Name ?? "");
        var mail = new BaseMail
        {
            MailType = MailType.Promotion,
            Title = $"title('{completed}')",
            ReceiverName = Owner.Name
        };
        mail.Header.SenderName = TodayAssignmentRules.RewardMailSender;
        mail.Header.ReceiverId = Owner.Id;
        mail.Body.Text = $"body('{completed}', '{BaseMail.EscapeLuaString(name)}')";
        mail.Body.SendDate = DateTime.UtcNow;
        mail.Body.RecvDate = DateTime.UtcNow;

        if (mail.SendWithItem(Owner.Inventory.MailAttachments, reward.ItemId, reward.ItemCount))
            Owner.SendMessage($"Your reward for completing {completed} Merit Quest(s) has been sent.");
        else
            Logger.Error($"Reward {reward.ItemId} x{reward.ItemCount} for {completed} merit quests could not be sent to {Owner.Name} ({Owner.Id})");
    }

    /// <summary>
    /// Locks all merit quests again and takes away those of the last day, finished or not
    /// </summary>
    public void ResetIfNewDay(DateTime utcNow)
    {
        List<Entry> old;
        lock (_lock)
        {
            if (utcNow.Date <= _day)
                return;
            _day = utcNow.Date;
            old = [.. _entries.Values];
            _entries.Clear();
        }

        foreach (var entry in old)
        {
            if (entry.State == TodayAssignmentState.Progress)
                Owner.Quests.DropQuest(entry.QuestId, true);
            entry.State = TodayAssignmentState.Locked;
            SendState(entry, false);
        }
    }

    /// <summary>
    /// Brings the merit quests and the quest list of the character in line, before the client gets either of them
    /// </summary>
    public void PrepareLogin()
    {
        lock (_lock)
        {
            foreach (var entry in _entries.Values)
                if (entry.State == TodayAssignmentState.Progress && !Owner.Quests.HasQuest(entry.QuestId))
                    entry.State = Owner.Quests.HasQuestCompleted(entry.QuestId) ? TodayAssignmentState.Done : TodayAssignmentState.Ready;
        }

        foreach (var questId in Owner.Quests.ActiveQuests.Keys.Where(TodayQuestGameData.Instance.IsMeritQuest).ToList())
        {
            lock (_lock)
                if (Find(questId, TodayAssignmentState.Progress) != null)
                    continue;
            Owner.Quests.DropQuest(questId, false);
        }
    }

    public void SendOnLogin()
    {
        List<Entry> entries;
        lock (_lock)
            entries = [.. _entries.Values.Where(entry => entry.State != TodayAssignmentState.Locked)];
        foreach (var entry in entries)
            SendState(entry, true);
    }

    private Entry Find(uint questId, TodayAssignmentState state)
    {
        return _entries.Values.FirstOrDefault(entry => entry.QuestId == questId && entry.State == state);
    }

    private void SetState(Entry entry, TodayAssignmentState state)
    {
        lock (_lock)
            entry.State = state;
    }

    private void SendState(Entry entry, bool initial)
    {
        // The quest stays unknown until the player accepts it
        var questId = entry.State >= TodayAssignmentState.Progress ? entry.QuestId : 0;
        Owner.SendPacket(new SCTodayAssignmentChangedPacket(entry.StepId, entry.GroupId, questId, (byte)entry.State, initial ? (byte)1 : (byte)0));
    }

    public void Load(MySqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT `step_id`,`group_id`,`quest_id`,`state` FROM character_today_assignments WHERE `owner` = @owner AND `day` = @day";
        command.Parameters.AddWithValue("@owner", Owner.Id);
        command.Parameters.AddWithValue("@day", _day);
        using var reader = command.ExecuteReader();
        lock (_lock)
        {
            _entries.Clear();
            while (reader.Read())
            {
                var entry = new Entry
                {
                    StepId = reader.GetUInt32(0), GroupId = reader.GetUInt32(1), QuestId = reader.GetUInt32(2), State = (TodayAssignmentState)reader.GetByte(3)
                };
                _entries[entry.StepId] = entry;
            }
        }
    }

    public void Save(MySqlConnection connection, MySqlTransaction transaction)
    {
        List<object[]> rows;
        lock (_lock)
        {
            rows = _entries.Values.Where(entry => entry.State != TodayAssignmentState.Locked)
                .Select(entry => new object[] { Owner.Id, entry.StepId, entry.GroupId, entry.QuestId, (byte)entry.State, _day }).ToList();
        }

        MySqlRows.WriteChanged(connection, transaction, "REPLACE INTO character_today_assignments(`owner`,`step_id`,`group_id`,`quest_id`,`state`,`day`)", rows);
    }
}
