using System.Numerics;

using AAEmu.Commons.Utils;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.DoodadObj.Funcs;

/// <summary>
/// The doodad calls an NPC when somebody uses it, like the wraith that guards an old well
/// </summary>
public class DoodadFuncSpawn : DoodadFuncTemplate
{
    // doodad_funcs
    private const uint TowardsUser = 1;

    /// <summary>The same settings a skill has for its summons, here seen from the doodad</summary>
    public SpawnEffect Summon { get; init; }

    public override void Use(BaseUnit caster, Doodad owner, uint skillId, int nextPhase = 0)
    {
        Logger.Debug($"DoodadFuncSpawn: skillId {skillId}, nextPhase {nextPhase}, SubType {Summon.SubType}");

        // The doodad goes on even when nobody appears, its quest must not depend on that
        owner.ToNextPhase = true;

        if (Summon.OwnerTypeId != BaseUnitType.Npc || caster is not Unit)
        {
            Logger.Warn($"DoodadFuncSpawn: doodad {owner.TemplateId} can not call {Summon.OwnerTypeId} {Summon.SubType}");
            return;
        }

        var spawner = owner.ParentWorld?.SpawnManager?.GetNpcSpawner(Summon.SubType, owner);
        if (spawner == null)
        {
            Logger.Warn($"DoodadFuncSpawn: no spawner for NPC {Summon.SubType} of doodad {owner.TemplateId}");
            return;
        }

        var distance = float.Lerp(Summon.PosDistanceMin, Summon.PosDistanceMax, Random.Shared.NextSingle());
        var angle = float.Lerp(Summon.PosAngleMin, Summon.PosAngleMax, Random.Shared.NextSingle());
        var around = Summon.PosDirId == TowardsUser ? caster : owner;
        var place = PlaceBeside(around.Transform.World.Position, around.Transform.World.Rotation.Z, distance, angle);
        var facing = Summon.OriDirId == TowardsUser ? caster : owner;

        spawner.Position.X = place.X;
        spawner.Position.Y = place.Y;
        spawner.Position.Z = place.Z;
        spawner.Position.Yaw = facing.Transform.World.Rotation.Z + Summon.OriAngle.DegToRad();
        spawner.RespawnTime = 0;
        spawner.DoSpawnEffect(spawner.Id, Summon, caster, owner);
    }

    internal static Vector3 PlaceBeside(Vector3 position, float yaw, float distance, float angle)
    {
        var direction = yaw + angle.DegToRad();
        return position + new Vector3(-distance * MathF.Sin(direction), distance * MathF.Cos(direction), 0f);
    }
}
