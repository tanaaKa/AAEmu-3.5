using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Utils.Scripts;

namespace AAEmu.Game.Scripts.Commands;

public class PackRaidCmd : ICommand
{
    public string[] CommandNames { get; set; } = ["packraid", "pack_raid"];

    public void OnLoad()
    {
        CommandManager.Instance.Register(CommandNames, this);
    }

    public string GetCommandLineHelp()
    {
        return "<status||now||clear> [player]";
    }

    public string GetCommandHelpText()
    {
        return "status shows the ambushes on trade packs, now sends raiders to you or a player, clear sends all raiders away.";
    }

    public void Execute(Character character, string[] args, IMessageOutput messageOutput)
    {
        switch (args.Length == 0 ? "status" : args[0].ToLower())
        {
            case "status":
                foreach (var line in PackRaidManager.Instance.Describe())
                    CommandManager.SendNormalText(this, messageOutput, line);
                break;
            case "now":
                var target = args.Length > 1 ? WorldManager.Instance.GetCharacter(args[1]) : character;
                CommandManager.SendNormalText(this, messageOutput, target == null ? $"{args[1]} is not online" : PackRaidManager.Instance.RaidNow(target));
                break;
            case "clear":
                CommandManager.SendNormalText(this, messageOutput, $"{PackRaidManager.Instance.Clear()} ambushes ended");
                break;
            default:
                CommandManager.SendDefaultHelpText(this, messageOutput);
                break;
        }
    }
}
