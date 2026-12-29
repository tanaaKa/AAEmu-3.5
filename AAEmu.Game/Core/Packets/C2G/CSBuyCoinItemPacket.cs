using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Buys what an object sells for coins, such as the designs for Gilda Stars on Mirage Isle
/// </summary>
public class CSBuyCoinItemPacket() : GamePacket(CSOffsets.CSBuyCoinItemPacket, 5)
{
    // Goods with a skill of their own have limits that only the skill checks
    private const uint BuySkillId = 14569;

    public override void Read(PacketStream stream)
    {
        var objId = stream.ReadBc();
        var id = stream.ReadUInt32();

        var character = Connection.ActiveChar;
        var doodad = character?.ParentWorld.GetDoodad(objId);
        if (doodad == null)
        {
            Logger.Warn($"BuyCoinItem, no such doodad objId: {objId}");
            return;
        }

        var func = DoodadManager.Instance.GetFunc(id);
        var template = func == null ? null : DoodadManager.Instance.GetFuncTemplate(func.FuncId, func.FuncType);
        if (OfferOf(func, template, doodad.FuncGroupId) is not { } offer)
        {
            Logger.Warn($"{character.Name} asked for offer {id} at object {doodad.TemplateId} in phase {doodad.FuncGroupId}, which does not sell it for coins");
            return;
        }

        var distance = MathUtil.CalculateDistance(character.Transform.World.Position, doodad.Transform.World.Position);
        if (distance > CSBuyItemsPacket.MaxObjectDistance)
        {
            character.SendErrorMessage(ErrorMessageType.TooFarAway);
            return;
        }

        Logger.Info($"{character.Name} buys item {offer.ItemId} at object {doodad.TemplateId} for {offer.CoinCount} of item {offer.CoinItemId}");
        offer.Use(character, doodad, 0);
    }

    /// <summary>
    /// The goods a function of an object sells for coins
    /// </summary>
    /// <param name="func"></param>
    /// <param name="template"></param>
    /// <param name="phase">The phase the object is in</param>
    /// <returns>Null when the object does not offer this right now</returns>
    internal static DoodadFuncPurchase OfferOf(DoodadFunc func, DoodadFuncTemplate template, uint phase)
    {
        return func?.GroupId == phase && func.SkillId == BuySkillId
            && template is DoodadFuncPurchase { CoinItemId: > 0, CoinCount: > 0 } offer
            ? offer
            : null;
    }
}
