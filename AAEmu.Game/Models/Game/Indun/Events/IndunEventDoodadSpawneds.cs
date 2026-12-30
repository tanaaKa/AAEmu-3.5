using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.Game.Models.Game.Indun.Events;

internal class IndunEventDoodadSpawneds : IndunEvent
{
    public uint DoodadAlmightyId { get; set; } // templateId
    public uint DoodadFuncGroupId { get; set; }

    public override void Subscribe(WorldInstance worldInstance)
    {
        worldInstance.Events.OnDoodadSpawn += OnDoodadSpawn;
    }

    public override void UnSubscribe(WorldInstance worldInstance)
    {
        worldInstance.Events.OnDoodadSpawn -= OnDoodadSpawn;
    }

    /// <summary>
    /// A chest or door that is there in its opened state means the boss of the room was beaten before
    /// </summary>
    private void OnDoodadSpawn(object sender, OnDoodadSpawnArgs args)
    {
        var doodad = args.Doodad;
        if (doodad == null || sender is not WorldInstance world) { return; }
        if (doodad.TemplateId != DoodadAlmightyId || doodad.FuncGroupId != DoodadFuncGroupId) { return; }

        Logger.Info($"IndunEventDoodadSpawneds - {doodad.TemplateId}, {DoodadFuncGroupId}");
        IndunManager.Instance.DoIndunActions(StartActionId, world);
    }
}
