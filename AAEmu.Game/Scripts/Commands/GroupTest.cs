using System.Globalization;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Utils.Scripts;

namespace AAEmu.Game.Scripts.Commands;

/// <summary>
/// Shortcuts for testing guilds and families
/// </summary>
public class GroupTest : ICommand
{
    public string[] CommandNames { get; set; } = ["grouptest", "group_test"];

    public void OnLoad()
    {
        CommandManager.Instance.Register(CommandNames, this);
    }

    public string GetCommandLineHelp()
    {
        return "<guildlevel|guildxp|familyxp|nowait|unprotect|endwar> [number]";
    }

    public string GetCommandHelpText()
    {
        return "Raises your guild to a level, gives XP to your guild or family, ends your waiting time after leaving a guild or family, " +
               "ends the war protection of your guild or ends its war with the current score.";
    }

    public void Execute(Character character, string[] args, IMessageOutput messageOutput)
    {
        var guild = character.Expedition;
        var number = args.Length > 1 && int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        switch (args.Length > 0 ? args[0].ToLowerInvariant() : "")
        {
            case "guildlevel" when guild != null && number is > 1 and <= 8:
                while (guild.Progress.Level < number && guild.RaiseLevel(guild.Progress.Level + 1, false))
                {
                }

                CommandManager.SendNormalText(this, messageOutput, $"{guild.Name} has level {guild.Progress.Level}");
                break;
            case "guildxp" when guild != null && number > 0:
                guild.AddExp(number);
                CommandManager.SendNormalText(this, messageOutput, $"{guild.Name} has {guild.Progress.Exp} XP, there is a limit for each day");
                break;
            case "familyxp" when character.Family != 0 && number > 0:
                FamilyManager.Instance.AddExp(character, number);
                break;
            case "nowait":
                RejoinWaits.Instance.Clear(character.Id);
                CommandManager.SendNormalText(this, messageOutput, "You can join a guild and a family at once");
                break;
            case "unprotect" when guild != null:
                ExpeditionWars.Instance.CancelProtection(character);
                break;
            case "endwar" when guild?.War is { } war:
                ExpeditionWars.Instance.End(war, DateTime.UtcNow);
                break;
            default:
                CommandManager.SendErrorText(this, messageOutput, $"Use {GetCommandLineHelp()}. You need a guild, a family or a war for some of them.");
                break;
        }
    }
}
