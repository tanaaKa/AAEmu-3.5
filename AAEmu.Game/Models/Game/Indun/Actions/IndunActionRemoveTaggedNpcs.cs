using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.Game.Models.Game.Indun.Actions;

internal class IndunActionRemoveTaggedNpcs : IndunAction
{
    public uint TagId { get; set; }

    public override void Execute(WorldInstance worldInstance)
    {
        foreach (var npc in GetTaggedNpcs(worldInstance))
        {
            // The controller of the waves would go on calling monsters into the empty room
            npc.ActivePlotState?.RequestCancellation();

            // The spawner has to know, otherwise the boss could not be called again
            if (npc.Spawner != null)
                npc.Spawner.Despawn(npc);
            else
                npc.Delete();
        }

        Logger.Info($"IndunActionRemoveTaggedNpcs: {TagId}");
    }

    private List<Npc> GetTaggedNpcs(WorldInstance worldInstance)
    {
        var npcList = new List<Npc>();

        foreach (var region in worldInstance.Regions)
        {
            region.GetList(npcList, 0);
        }

        var taggedNpcIds = TagsGameData.Instance.GetIdsByTagId(TagsGameData.TagType.Npcs, TagId);
        return npcList.Where(npc => !npc.IsDead && taggedNpcIds.Contains(npc.TemplateId)).ToList();
    }
}
