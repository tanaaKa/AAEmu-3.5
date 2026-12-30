using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.Game.Models.Game.Indun.Events;

internal class IndunEventNpcSpawneds : IndunEvent
{
    public uint NpcId { get; set; }

    public override void Subscribe(WorldInstance worldInstance)
    {
        worldInstance.Events.OnUnitSpawn += OnUnitSpawn;
    }

    public override void UnSubscribe(WorldInstance worldInstance)
    {
        worldInstance.Events.OnUnitSpawn -= OnUnitSpawn;
    }

    /// <summary>
    /// Shuts the doors behind a boss that was called. A boss that stands there from the beginning must not lock the players out.
    /// </summary>
    private void OnUnitSpawn(object sender, OnUnitSpawnArgs args)
    {
        if (args.Npc is not Npc npc || sender is not WorldInstance world) { return; }
        if (npc.TemplateId != NpcId) { return; }
        if (!world.SpawnManager.IsNpcEventSpawner(npc.Spawner)) { return; }

        Logger.Info($"IndunEventNpcSpawneds - {NpcId}");
        IndunManager.Instance.DoIndunActions(StartActionId, world);
    }
}
