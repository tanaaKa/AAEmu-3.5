using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Utils.Scripts;

namespace AAEmu.Game.Scripts.Commands;

public class ResetSkillCooldowns : ICommand
{
    public string[] CommandNames { get; set; } = ["resetcd", "resetskillcooldowns", "rcd"];

    public void OnLoad()
    {
        CommandManager.Instance.Register(CommandNames, this);
    }

    public string GetCommandLineHelp()
    {
        return "[player]";
    }

    public string GetCommandHelpText()
    {
        return "Resets the cooldowns of skills and items for yourself or for a player who is online.";
    }

    public void Execute(Character character, string[] args, IMessageOutput messageOutput)
    {
        var target = args.Length > 0 ? WorldManager.Instance.GetCharacter(args[0]) : character;
        if (target == null)
        {
            CommandManager.SendErrorText(this, messageOutput, $"Player {args[0]} is not online");
            return;
        }

        target.ResetAllSkillCooldowns(false);
        // Items are not among the skills above
        foreach (var skillId in target.Cooldowns.Cooldowns.Keys)
            target.ResetSkillCooldown(skillId, false);
        CommandManager.SendNormalText(this, messageOutput, $"Reset the cooldowns of {target.Name}");
    }
}
