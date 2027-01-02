using AAEmu.Commons.Utils;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.World;
using NLog;

namespace AAEmu.Game.Core.Managers.World;

public class AreaTriggerManager : Singleton<AreaTriggerManager>, IAreaTriggerManager
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private static readonly TimeSpan s_countInterval = TimeSpan.FromMinutes(30);

    private readonly HashSet<AreaTrigger> _areaTriggers = [];
    private List<AreaTrigger> _addQueue = [];
    private List<AreaTrigger> _removeQueue = [];

    private readonly object _addLock = new();
    private readonly object _remLock = new();
    private readonly object _attachLock = new();
    private DateTime _nextCountAt = DateTime.UtcNow + s_countInterval;

    public void Initialize()
    {
        TickManager.Instance.OnTick.Subscribe(Tick, TimeSpan.FromMilliseconds(200), true);
    }

    public void AddAreaTrigger(AreaTrigger trigger)
    {
        // Several threads give areas to the same object, an unguarded list ends up with empty places
        if ((trigger.Source ?? trigger.Owner) is { } source)
        {
            lock (_attachLock)
                source.AttachAreaTriggers.Add(trigger);
        }

        lock (_addLock)
        {
            _addQueue.Add(trigger);
        }
    }

    public void RemoveAreaTrigger(AreaTrigger trigger)
    {
        if (trigger == null || !trigger.TryClose())
            return;

        if ((trigger.Source ?? trigger.Owner) is { } source)
        {
            lock (_attachLock)
                source.AttachAreaTriggers.Remove(trigger);
        }

        lock (_remLock)
        {
            _removeQueue.Add(trigger);
        }

        trigger.OnDelete();
    }

    /// <summary>
    /// Ends all areas an object has made, for when it leaves the phase they belong to or is deleted
    /// </summary>
    public void RemoveAreaTriggersOf(Doodad source)
    {
        List<AreaTrigger> triggers;
        lock (_attachLock)
        {
            if (source.AttachAreaTriggers.Count == 0)
                return;
            triggers = [.. source.AttachAreaTriggers];
        }

        foreach (var trigger in triggers)
            RemoveAreaTrigger(trigger);
    }

    /// <summary>
    /// The areas an object has made
    /// </summary>
    public List<AreaTrigger> GetAreaTriggersOf(Doodad source)
    {
        lock (_attachLock)
            return [.. source.AttachAreaTriggers];
    }

    public void Tick(TimeSpan delta)
    {
        try
        {
            lock (_addLock)
            {
                if (_addQueue.Count > 0)
                    _areaTriggers.UnionWith(_addQueue);
                _addQueue = [];
            }

            foreach (var trigger in _areaTriggers)
            {
                // One that fails must not keep the others from running
                try
                {
                    // The object that made the area can go without anybody near to see it
                    if (trigger.IsAbandoned)
                        RemoveAreaTrigger(trigger);
                    else if (trigger.Owner?.Region?.HasPlayerActivity() ?? false)
                        trigger.Tick(delta);
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"Error in area trigger of doodad {trigger.Owner?.TemplateId}, skill {trigger.SkillId}");
                }
            }

            // Taken out of the queue first, so that nobody who deletes an object waits for the rest of this
            List<AreaTrigger> removed;
            lock (_remLock)
            {
                removed = _removeQueue;
                _removeQueue = [];
            }

            _areaTriggers.ExceptWith(removed);

            if (DateTime.UtcNow >= _nextCountAt)
            {
                _nextCountAt = DateTime.UtcNow + s_countInterval;
                Logger.Info($"{_areaTriggers.Count} area triggers are in use");
            }
        }
        catch (Exception e)
        {
            Logger.Error(e, "Error in AreaTrigger tick !");
        }
    }
}
