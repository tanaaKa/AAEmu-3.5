using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Mails;
using NLog;

namespace AAEmu.Game.Models.Game.Char;

public class CharacterMails
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private Character Self { get; set; }
    public CountUnreadMail UnreadMailCount { get; set; }

    public CharacterMails(Character self)
    {
        Self = self;

        UnreadMailCount = new CountUnreadMail
        {
            TotalSent = 0,
        };
        UnreadMailCount.ResetReceived();
    }

    /// <summary>
    /// Counts the letters before the character enters the world.
    /// The client never asks for the list while the total is 0.
    /// </summary>
    public void CountReceived(IEnumerable<BaseMail> mails)
    {
        UnreadMailCount.ResetReceived();
        foreach (var mail in mails)
        {
            if (mail.Header.ReceiverId != Self.Id)
                continue;

            var isRead = mail.Header.Status == MailStatus.Read;
            // The delivery task counts letters that arrived while the character was offline
            if (!isRead && !mail.IsDelivered)
                continue;

            UnreadMailCount.UpdateTotal(mail.MailType, 1);
            if (!isRead)
                UnreadMailCount.UpdateUnread(mail.MailType, 1);
        }
    }

    /// <summary>
    /// Sends the list the client asked for, or all of them when it is not known which one it wants
    /// </summary>
    public void OpenMailbox(MailBoxListKind kind = MailBoxListKind.None)
    {
        var before = (UnreadMailCount.TotalReceived, UnreadMailCount.TotalMiaReceived, UnreadMailCount.TotalCommercialReceived);
        var mails = MailManager.Instance.GetCurrentMailList(Self.Id).Values.ToList();
        foreach (var mail in mails.Where(mail => mail.Header.ReceiverId == Self.Id))
            mail.IsDelivered = true;
        CountReceived(mails);
        // The mailbox keeps loading while the client expects more mails than there are.
        // A total that did not change is not sent, the client could answer with another request.
        if (before != (UnreadMailCount.TotalReceived, UnreadMailCount.TotalMiaReceived, UnreadMailCount.TotalCommercialReceived))
            SendUnreadMailCount();

        var kinds = kind != MailBoxListKind.None && Enum.IsDefined(kind)
            ? [kind]
            : new[] { MailBoxListKind.Inbox, MailBoxListKind.Outbox, MailBoxListKind.Commercial, MailBoxListKind.Mia };
        foreach (var listKind in kinds)
            SendMailList(listKind, mails.Where(mail => IsInList(mail, listKind)).ToList());

        Logger.Info($"[MAIL] {Self.Name} ({Self.Id}) asked for the list {kind}, inbox {UnreadMailCount.TotalReceived} ({UnreadMailCount.UnreadReceived} new), " +
                    $"marketplace {UnreadMailCount.TotalCommercialReceived} ({UnreadMailCount.UnreadCommercialReceived} new)");
    }

    private void SendMailList(MailBoxListKind kind, List<BaseMail> mails)
    {
        foreach (var mail in mails)
        {
            Self.SendPacket(new SCMailListPacket(kind == MailBoxListKind.Outbox, mails.Count, mail.Header, kind));
            // The mailbox of the marketplace shows nothing at all until it has the text of every mail in it
            if (kind == MailBoxListKind.Commercial)
            {
                mail.RenumberSlots();
                Self.SendPacket(new SCMailBodyPacket(true, false, mail.Body, false, UnreadMailCount));
            }
        }
        Self.SendPacket(new SCMailListEndPacket(kind, UnreadMailCount));
    }

    private bool IsInList(BaseMail mail, MailBoxListKind kind)
    {
        if (kind == MailBoxListKind.Outbox)
            return mail.Header.SenderId == Self.Id;

        if (mail.Header.ReceiverId != Self.Id)
            return false;

        if (CountUnreadMail.IsCommercial(mail.MailType))
            return kind == MailBoxListKind.Commercial;

        return kind == (mail.MailType == MailType.MiaRecv ? MailBoxListKind.Mia : MailBoxListKind.Inbox);
    }

    public void ReadMail(bool isSent, long id)
    {
        if (FindMailboxMail(id, isSent) is { } mail)
        {
            if (mail.Header.Status == MailStatus.Unread && !isSent)
            {
                UnreadMailCount.UpdateUnread(mail.MailType, -1);
                mail.OpenDate = DateTime.UtcNow;
                mail.Header.Status = MailStatus.Read;
                mail.IsDelivered = true;
            }
            // The client shows the attachments in the order of the body, the answers to taking them name the slot
            if (!isSent)
                mail.RenumberSlots();
            Self.SendPacket(new SCMailBodyPacket(false, isSent, mail.Body, true, UnreadMailCount));
            Self.SendPacket(new SCMailStatusUpdatedPacket(isSent, id, mail.Header.Status, mail.MailType));
            SendUnreadMailCount();
        }
    }

    public void SendUnreadMailCount()
    {
        Self.SendPacket(new SCCountUnreadMailPacket(UnreadMailCount));
    }

    public MailResult SendMailToPlayer(MailType mailType, string receiverName, string title, string text, byte attachments, int money0, int money1, int money2, long extra, List<(SlotType, byte)> itemSlots)
    {
        if (mailType == MailType.BattlefieldReward)
            return MailResult.InvalidLetterFormat;

        if (string.IsNullOrWhiteSpace(receiverName) || NameManager.Instance.GetCharacterId(receiverName) == 0)
        {
            return MailResult.UnableToFindRecipient;
        }

        var mail = new MailPlayerToPlayer(Self, receiverName) {
            MailType = mailType,
            Title = title,
            Header = {
                Attachments = attachments,
                Extra = extra
                },
            Body =
            {
                Text = text,
                SendDate = DateTime.UtcNow,
                RecvDate = DateTime.UtcNow
            }
        };

        mail.AttachMoney(money0, money1, money2);

        // First verify source items, and add them to the attachments of body
        if (!mail.PrepareAttachmentItems(itemSlots))
        {
            // Self.SendErrorMessage(ErrorMessageType.MailInvalidItem);
            return MailResult.InvalidSlot;
        }

        // With attachments in place, we can calculate the send fee
        var mailFee = mail.GetMailFee();
        if (mailFee + money0 > Self.Money)
        {
            // Self.SendErrorMessage(ErrorMessageType.MailNotEnoughMoney);
            return MailResult.InsufficientCoins;
        }

        if (!mail.FinalizeAttachments())
            return MailResult.InvalidSlot; // Should never fail at this point

        // Add delay if not a normal snail mail
        if (mailType == MailType.Normal)
            mail.Body.RecvDate = DateTime.UtcNow + MailManager.NormalMailDelay;

        // Send it
        if (mail.Send())
        {
            Self.SendPacket(new SCMailSentPacket(mail.Header, itemSlots.ToArray()));
            // Take the fee
            Self.SubtractMoney(SlotType.Inventory, mailFee + money0);
            return MailResult.Success;
        }
        else
        {
            return MailResult.MailErrorOccurred;
        }
    }

    public bool GetAttached(long mailId, bool takeMoney, bool takeItems, bool takeAllSelected, ulong specifiedItemId = 0)
    {
        var res = false;
        if (FindMailboxMail(mailId, false) is { } thisMail)
        {
            res = true;
            var tookMoney = false;
            if (thisMail.MailType == MailType.AucOffSuccess && thisMail.Body.CopperCoins > 0 && takeMoney)
            {
                if (Self.LaborPower < 1)
                {
                    Self.SendErrorMessage(ErrorMessageType.NotEnoughLaborPower);
                    takeMoney = false;
                }
                else
                {
                    Self.ChangeLabor(-1, (int)ActabilityType.Commerce);
                }
            }
            if (thisMail.Body.CopperCoins > 0 && takeMoney)
            {
                Self.ChangeMoney(SlotType.Inventory, thisMail.Body.CopperCoins);
                thisMail.Body.CopperCoins = 0;
                tookMoney = true;
            }

            var itemSlotList = new List<ItemIdAndLocation>();
            var obtained = new List<(uint TemplateId, int Grade, int Count)>();
            // Check if items need to be taken, and add them to a list
            if (takeItems)
            {
                var toRemove = new List<Item>();
                foreach (var itemAttachment in thisMail.Body.Attachments)
                {
                    // if not our specified item, skip this slot
                    if (specifiedItemId > 0 && itemAttachment.Id != specifiedItemId)
                        continue;

                    // Sanity-check
                    if (itemAttachment.Id != 0)
                    {
                        // Free Space Check
                        if (Self.Inventory.Bag.SpaceLeftForItem(itemAttachment, out var foundItems) >= itemAttachment.Count)
                        {
                            Item stackItem = null;
                            // Check if we can stack the item onto an existing one
                            if (itemAttachment.Template.MaxCount > 1 && foundItems.Count > 0)
                            {
                                foreach (var fi in foundItems)
                                {
                                    if (fi.Count + itemAttachment.Count <= fi.Template.MaxCount)
                                    {
                                        stackItem = fi;
                                        break;
                                    }
                                }
                            }

                            var itemIdAndLocation = new ItemIdAndLocation
                            {
                                Id = itemAttachment.Id,
                                SlotType = itemAttachment.SlotType,
                                Slot = (byte)itemAttachment.Slot
                            };

                            // Move item to player inventory, stacking it changes its count
                            var taken = (itemAttachment.TemplateId, (int)itemAttachment.Grade, itemAttachment.Count);
                            if (Self.Inventory.Bag.AddOrMoveExistingItem(ItemTaskType.Mail, itemAttachment, stackItem?.Slot ?? -1))
                            {
                                itemSlotList.Add(itemIdAndLocation);
                                obtained.Add(taken);
                                toRemove.Add(itemAttachment);
                            }
                            else
                            {
                                // The free space can be spread over several stacks that do not take the item as a whole
                                Self.SendErrorMessage(ErrorMessageType.BagFull);
                                res = false;
                            }
                        }
                        else
                        {
                            // Bag Full
                            Self.SendErrorMessage(ErrorMessageType.BagFull);
                            res = false;
                        }
                    }
                }
                // Removed those marked to be taken
                foreach (var ia in toRemove)
                {
                    thisMail.Body.Attachments.Remove(ia);
                    thisMail.IsDirty = true;
                }

            }
            thisMail.Header.Attachments = thisMail.GetTotalAttachmentCount();
            if (tookMoney)
                thisMail.IsDirty = true;

            SendAttachmentsTaken(mailId, tookMoney, itemSlotList, takeAllSelected);
            ReportTaken(thisMail.MailType, tookMoney, obtained);

            // Mark mail as read in case we took at least one item from it
            if (thisMail.Header.Status == MailStatus.Unread && (tookMoney || itemSlotList.Count > 0))
            {
                thisMail.Header.Status = MailStatus.Read;
                thisMail.OpenDate = DateTime.UtcNow;
                UnreadMailCount.UpdateUnread(thisMail.MailType, -1);
                Self.SendPacket(new SCMailStatusUpdatedPacket(false, mailId, MailStatus.Read, thisMail.MailType));
                SendUnreadMailCount();
                thisMail.IsDirty = true;
            }

            // TODO: if source player is online, update their mail info (sent tab)
        }
        else
        {
            Self.SendErrorMessage(ErrorMessageType.MailInvalid);
            SendAttachmentsTaken(mailId, false, [], takeAllSelected);
        }

        return res;
    }

    /// <summary>
    /// Counts what came by mail for the achievements. Mail from players and returned goods are left out because the items are not new.
    /// </summary>
    private void ReportTaken(MailType mailType, bool tookMoney, List<(uint TemplateId, int Grade, int Count)> items)
    {
        if (mailType == MailType.AucOffSuccess && tookMoney)
            AchievementManager.Instance.ReportAuctionSold(Self);
        if (mailType == MailType.AucBidWin && items.Count > 0)
            AchievementManager.Instance.ReportAuctionBought(Self);

        if (mailType is not (MailType.AucBidWin or MailType.Promotion or MailType.Charged or MailType.SysExpress
            or MailType.SysSellBackpack or MailType.BattlefieldReward))
            return;

        foreach (var (templateId, grade, count) in items)
            AchievementManager.Instance.ReportItemAcquired(Self, templateId, grade, count);
    }

    /// <summary>
    /// Tells the client what was taken, one packet for the money and one for each item.
    /// Several items in one packet did not arrive correctly.
    /// </summary>
    private void SendAttachmentsTaken(long mailId, bool tookMoney, List<ItemIdAndLocation> items, bool takeAll)
    {
        var parts = new List<(bool Money, List<ItemIdAndLocation> Items)>();
        if (tookMoney)
            parts.Add((true, []));
        foreach (var item in items)
            parts.Add((false, [item]));
        // After "receive all" the mailbox waits until it hears that the mail is done, even if nothing could be taken
        if (takeAll && parts.Count == 0)
            parts.Add((false, []));

        // Only the last packet ends the wait, the client goes on to the next selected mail then
        for (var i = 0; i < parts.Count; i++)
            Self.SendPacket(new SCAttachmentTakenPacket(mailId, parts[i].Money, false, takeAll && i == parts.Count - 1, parts[i].Items));
    }

    public void DeleteMail(long id, bool isSent)
    {
        if (!isSent && FindMailboxMail(id, false) is { } mail)
        {
            if (mail.Header.Attachments <= 0)
            {
                UnreadMailCount.UpdateTotal(mail.MailType, -1);
                // ReSharper disable ConditionIsAlwaysTrueOrFalse
                if (mail.Header.Status != MailStatus.Read)
                {
                    UnreadMailCount.UpdateUnread(mail.MailType, -1);
                    Self.SendPacket(new SCMailDeletedPacket(isSent, id, true, UnreadMailCount));
                }
                else
                {
                    Self.SendPacket(new SCMailDeletedPacket(isSent, id, false, UnreadMailCount));
                }
                // ReSharper enable ConditionIsAlwaysTrueOrFalse
                MailManager.Instance.DeleteMail(id);
                SendUnreadMailCount();
            }
        }
    }

    /// <summary>
    /// Sends a letter back to its sender with everything that is still in it
    /// </summary>
    public void ReturnMail(long id)
    {
        var mail = FindMailboxMail(id, false);
        var result = CheckReturn(mail);
        if (result == MailResult.Success)
        {
            var wasUnread = mail.Header.Status != MailStatus.Read;
            // The letter belongs to the sender from here on
            if (mail.ReturnToSender(true))
            {
                UnreadMailCount.UpdateTotal(mail.MailType, -1);
                if (wasUnread)
                    UnreadMailCount.UpdateUnread(mail.MailType, -1);
                SendUnreadMailCount();
                return;
            }

            result = MailResult.MailErrorOccurred;
        }

        // The packet always has room for ten items
        Self.SendPacket(new SCMailFailedPacket(result, new (SlotType, byte)[MailBody.MaxMailAttachments], false));
    }

    private static MailResult CheckReturn(BaseMail mail)
    {
        if (mail == null)
            return MailResult.CanNotFindMail;
        if (!AppConfiguration.Instance.ExtraFeatures.ReturnMail || mail.Header.Returned || !mail.CanReturnMail(true))
            return MailResult.ReturnsNotAllowed;

        // A letter to somebody who no longer exists would be lost
        return string.Equals(NameManager.Instance.GetCharacterName(mail.Header.SenderId), mail.Header.SenderName, StringComparison.OrdinalIgnoreCase)
            ? MailResult.Success
            : MailResult.UnableToFindRecipient;
    }

    private BaseMail FindMailboxMail(long id, bool isSent)
    {
        var mail = MailManager.Instance.GetMailById(id);
        if (mail == null)
            return null;

        var characterId = isSent ? mail.Header.SenderId : mail.Header.ReceiverId;
        return characterId == Self.Id ? mail : null;
    }
}
