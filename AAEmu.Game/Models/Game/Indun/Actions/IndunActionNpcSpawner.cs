using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.Game.Models.Game.Indun.Actions;

internal class IndunActionNpcSpawner : IndunAction
{
    public override void Execute(WorldInstance worldInstance)
    {
        if (SkillManager.Instance.GetEffectTemplate(DetailId, nameof(NpcSpawnerSpawnEffect)) is not NpcSpawnerSpawnEffect effect)
        {
            Logger.Warn($"IndunActionNpcSpawner: spawn effect {DetailId} does not exist");
            return;
        }

        var spawners = worldInstance.SpawnManager.GetNpcSpawner(effect.SpawnerId);
        if (spawners.Count == 0)
            Logger.Info($"IndunActionNpcSpawner: spawner {effect.SpawnerId} has no place in {worldInstance}");

        foreach (var spawner in spawners)
        {
            var npc = spawner.ForceSpawn(0);
            if (npc != null)
                npc.Spawner.RespawnTime = 0;
        }
    }
}
