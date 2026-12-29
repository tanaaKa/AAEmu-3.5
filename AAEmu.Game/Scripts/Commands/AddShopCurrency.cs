using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Utils.Scripts;

namespace AAEmu.Game.Scripts.Commands;

/// <summary>
/// Shows or changes one of the two marketplace currencies of a player
/// </summary>
public abstract class AddShopCurrency : ICommand
{
    public abstract string[] CommandNames { get; set; }
    protected abstract string CurrencyName { get; }

    protected abstract int GetBalance(Character player);
    protected abstract bool Add(Character player, int amount);
    protected abstract void SendBalance(Character player, int balance);

    public void OnLoad()
    {
        CommandManager.Instance.Register(CommandNames, this);
    }

    public string GetCommandLineHelp()
    {
        return "(target) [amount]";
    }

    public string GetCommandHelpText()
    {
        return $"Adds [amount] of {CurrencyName} to the account of a player who is online, a negative amount takes them away. " +
               "Without [amount] it shows how many the account has.";
    }

    public void Execute(Character character, string[] args, IMessageOutput messageOutput)
    {
        var targetPlayer = WorldManager.Instance.GetTargetOrSelf(character, args.Length > 0 ? args[0] : null, out var firstArg);
        var balance = GetBalance(targetPlayer);

        if (args.Length <= firstArg)
        {
            CommandManager.SendNormalText(this, messageOutput, $"{targetPlayer.Name} has {balance} {CurrencyName}");
            return;
        }

        // A name of somebody who is offline ends up here as well
        if (!int.TryParse(args[firstArg], out var amount))
        {
            CommandManager.SendErrorText(this, messageOutput, $"{args[firstArg]} is neither an amount nor a player who is online");
            return;
        }

        amount = LimitChange(balance, amount);
        if (amount != 0 && !Add(targetPlayer, amount))
        {
            CommandManager.SendErrorText(this, messageOutput, $"The {CurrencyName} of {targetPlayer.Name} could not be saved");
            return;
        }

        balance = GetBalance(targetPlayer);
        SendBalance(targetPlayer, balance);
        CommandManager.SendNormalText(this, messageOutput, $"changed the {CurrencyName} of {targetPlayer.Name} by {amount} to {balance}");
        if (character.Id != targetPlayer.Id)
            targetPlayer.SendMessage($"[GM] {character.Name} has changed your {CurrencyName} by {amount}");
    }

    /// <summary>
    /// Keeps a balance between 0 and the highest number the database can hold
    /// </summary>
    internal static int LimitChange(int balance, int amount) => (int)(Math.Clamp((long)balance + amount, 0, int.MaxValue) - balance);
}

public class AddCredits : AddShopCurrency
{
    public override string[] CommandNames { get; set; } = ["addcredits", "add_credits", "credits"];
    protected override string CurrencyName => "credits";

    protected override int GetBalance(Character player) => AccountManager.Instance.GetAccountDetails(player.AccountId).Credits;
    protected override bool Add(Character player, int amount) => AccountManager.Instance.AddCredits(player.AccountId, amount);
    protected override void SendBalance(Character player, int balance) => player.SendPacket(new SCICSCashPointPacket(balance));
}

public class AddLoyalty : AddShopCurrency
{
    public override string[] CommandNames { get; set; } = ["addloyalty", "add_loyalty", "loyalty"];
    protected override string CurrencyName => "loyalty tokens";

    protected override int GetBalance(Character player) => AccountManager.Instance.GetAccountDetails(player.AccountId).Loyalty;
    protected override bool Add(Character player, int amount) => AccountManager.Instance.AddLoyalty(player.AccountId, amount);

    protected override void SendBalance(Character player, int balance)
    {
        player.BmPoint = balance;
        player.SendPacket(new SCBmPointPacket(balance));
    }
}
