using AAEmu.Commons.Utils;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Buffs;

namespace AAEmu.Game.Core.Managers;

public class ManaRegenManager(ITickManager tickManager) : Singleton<ManaRegenManager>, IManaRegenManager
{
    private int UpdateDelay { get; set; } = 200; // Buff tick interval in milliseconds
    private static object Lock { get; } = new();
    private Dictionary<uint, ManaRegenTemplate> Registrations { get; set; }

    public void Initialize()
    {
        Registrations = new Dictionary<uint, ManaRegenTemplate>();
        tickManager.OnTick.Subscribe(Tick, TimeSpan.FromMilliseconds(UpdateDelay), true);
    }

    internal void Register(Character player, ManaRegenTemplate template)
    {
        lock (Lock)
        {
            // An entry from before a new login belongs to a character that has left
            if (!Registrations.TryGetValue(player.Id, out var entry) || !ReferenceEquals(entry.Owner, player))
            {
                Registrations[player.Id] = template;
            }

            // If nothing set, delete
            //Registrations.Remove(player.Id);
        }
    }

    private void Tick(TimeSpan delta)
    {
        // Applied outside the lock: ApplyBuff takes the character's buff lock, and a thread that is adding a buff
        // holds that one while it waits for this lock in Register. Holding both ways round deadlocks the server.
        List<ManaRegenTemplate> entries;
        lock (Lock)
        {
            if (Registrations.Count <= 0)
                return;

            entries = [.. Registrations.Values];
        }

        foreach (var entry in entries)
        {
            if (!entry.ApplyBuff(entry.Owner))
            {
                UnRegister(entry);
                entry.Owner.Buffs.RemoveBuff((uint)BuffConstants.Dash);
            }
        } // for each player
    }

    private void UnRegister(ManaRegenTemplate entry)
    {
        lock (Lock)
        {
            if (Registrations.TryGetValue(entry.Owner.Id, out var current) && ReferenceEquals(current, entry))
                Registrations.Remove(entry.Owner.Id);
        }
    }
}
