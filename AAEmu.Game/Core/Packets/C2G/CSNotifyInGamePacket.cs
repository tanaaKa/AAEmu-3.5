using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSNotifyInGamePacket() : GamePacket(CSOffsets.CSNotifyInGamePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // No data
    }

    public override void Execute()
    {
        Connection.ActiveChar.IsOnline = true;

        Connection.ActiveChar.Spawn();

        // Joining channel 1 (shout) will automatically also join /lfg and /trade for that zone on the client-side
        // Back in 1.x /trade was zone based, not faction based
        ChatManager.Instance.GetZoneChat(Connection.ActiveChar.Transform.ZoneId).JoinAndAnnounce(Connection.ActiveChar); // shout, trade, lfg
        ChatManager.Instance.GetNationChat(Connection.ActiveChar.Race).JoinChannel(Connection.ActiveChar); // nation
        Connection.ActiveChar.SendPacket(new SCJoinedChatChannelPacket(ChatType.Judge, 0, Connection.ActiveChar.Faction.MotherId)); //trial
        ChatManager.Instance.GetFactionChat(Connection.ActiveChar.Faction.MotherId).JoinChannel(Connection.ActiveChar); // faction

        // TODO: Maybe move to spawn character?
        TeamManager.Instance.UpdateAtLogin(Connection.ActiveChar);
        Connection.ActiveChar.Expedition?.OnCharacterLogin(Connection.ActiveChar);
        ExpeditionWars.Instance.OnEnterWorld(Connection.ActiveChar);
        GroupLevelBuffs.Refresh(Connection.ActiveChar);

        Connection.ActiveChar.UpdateGearBonuses(null, null);

        if (CharacterBlessUthstin.Enabled)
            Connection.ActiveChar.BlessUthstin?.SendLoginApply();

        ExpansionScrolls.ExchangeOwned(Connection.ActiveChar);

        // Achievements are pushed, never requested: resolve the state the engine can prove on its
        // own, re-evaluate everything, then send the list the client opens its window from.
        AchievementManager.Instance.OnEnterWorld(Connection.ActiveChar);
        ScheduleItemManager.Instance.OnEnterWorld(Connection.ActiveChar);
        AttendanceManager.Instance.OnEnterWorld(Connection.ActiveChar, DateTime.UtcNow);
        Connection.ActiveChar.TodayAssignments.SendOnLogin();
        // The states sent with the character selection come before the client has a character to show them for
        ZoneManager.Instance.SendConflictStates(Connection.ActiveChar);
        Connection.ActiveChar.SendArenaVisitCounts();
        IndunManager.Instance.SendVisitCounts(Connection.ActiveChar);
        DominionManager.Instance.SendTo(Connection.ActiveChar);
        ResidentManager.Instance.OnEnterWorld(Connection.ActiveChar);
        GameScheduleManager.Instance.SendScheduledEvents(Connection.ActiveChar);
        TrialManager.Instance.HandlePlayerLogin(Connection.ActiveChar);

        Logger.Info($"NotifyInGame: {Connection.ActiveChar?.Name} ({Connection.ActiveChar?.Id})");
    }
}
