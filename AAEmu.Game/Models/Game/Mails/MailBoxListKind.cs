namespace AAEmu.Game.Models.Game.Mails;

/// <summary>
/// The lists of the client, it asks for each one separately
/// </summary>
public enum MailBoxListKind : byte
{
    None = 0,
    Inbox = 1,
    Outbox = 2,
    Commercial = 3,
    Mia = 4
}
