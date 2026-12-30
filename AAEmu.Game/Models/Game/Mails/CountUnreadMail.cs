using AAEmu.Commons.Network;

namespace AAEmu.Game.Models.Game.Mails;

public class CountUnreadMail : PacketMarshaler
{
    public int TotalSent { get; set; }
    public int TotalReceived { get; set; }
    public int TotalMiaReceived { get; set; }
    public int TotalCommercialReceived { get; set; }
    public int UnreadSent { get; set; }
    public int UnreadReceived { get; set; }
    public int UnreadMiaReceived { get; set; }
    public int UnreadCommercialReceived { get; set; }

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(TotalSent);
        stream.Write(TotalReceived);
        stream.Write(TotalMiaReceived);
        stream.Write(TotalCommercialReceived);
        stream.Write(UnreadSent);
        stream.Write(UnreadReceived);
        stream.Write(UnreadMiaReceived);
        stream.Write(UnreadCommercialReceived);

        return stream;
    }

    public void ResetReceived()
    {
        TotalReceived = 0;
        TotalMiaReceived = 0;
        TotalCommercialReceived = 0;
        UnreadReceived = 0;
        UnreadMiaReceived = 0;
        UnreadCommercialReceived = 0;
    }

    /// <summary>
    /// Whether the client puts a mail into the mailbox of the marketplace
    /// </summary>
    public static bool IsCommercial(MailType mailType) => mailType is MailType.Charged or MailType.Promotion;

    /// <summary>
    /// Counts mails that arrive or go. The client lists as many mails as the total says.
    /// </summary>
    public void UpdateTotal(MailType mailType, int amount)
    {
        if (IsCommercial(mailType))
            TotalCommercialReceived += amount;
        else if (mailType == MailType.MiaRecv)
            TotalMiaReceived += amount;
        else
            TotalReceived += amount;
    }

    /// <summary>
    /// Counts mails that are new or were read. A mail that was read stays in the total.
    /// </summary>
    public void UpdateUnread(MailType mailType, int amount)
    {
        if (IsCommercial(mailType))
            UnreadCommercialReceived += amount;
        else if (mailType == MailType.MiaRecv)
            UnreadMiaReceived += amount;
        else
            UnreadReceived += amount;
    }
}
