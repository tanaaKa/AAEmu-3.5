using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Quests.Acts;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Utils.Scripts;
using NLog;

namespace AAEmu.Game.Scripts.Commands;

/// <summary>
/// Gets rid of a trade pack that the client does not let go, such as the elk calf of quest 3840
/// </summary>
public class DropPack : ICommand
{
    /// <summary>
    /// Everybody can put down the own pack, helping others takes a GM
    /// </summary>
    private const int LevelForOthers = 100;

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public string[] CommandNames { get; set; } = ["droppack"];

    public void OnLoad()
    {
        CommandManager.Instance.Register(CommandNames, this);
    }

    public string GetCommandLineHelp()
    {
        return "[player] [reset]";
    }

    public string GetCommandHelpText()
    {
        return "Puts down the quest pack you carry. A GM can name a player, and reset removes the pack and gives up its quest.";
    }

    public void Execute(Character character, string[] args, IMessageOutput messageOutput)
    {
        var owner = character;
        var reset = false;
        if (args.Length > 0)
        {
            if (CharacterManager.Instance.GetEffectiveAccessLevel(character) < LevelForOthers)
            {
                CommandManager.SendErrorText(this, messageOutput, "Only a GM can do this for others. Use /droppack alone for your own pack.");
                return;
            }

            owner = WorldManager.Instance.GetCharacter(args[0]);
            if (owner == null)
            {
                CommandManager.SendErrorText(this, messageOutput, $"{args[0]} is not online.");
                return;
            }

            reset = args.Length > 1 && args[1].Equals("reset", StringComparison.OrdinalIgnoreCase);
            if (args.Length > 1 && !reset)
            {
                CommandManager.SendDefaultHelpText(this, messageOutput);
                return;
            }
        }

        var pack = owner.Inventory.GetEquippedBySlot(EquipmentItemSlot.Backpack);
        if (pack?.Template is not BackpackTemplate { BackpackType: not BackpackType.Glider })
        {
            CommandManager.SendErrorText(this, messageOutput, $"{owner.Name} carries no trade pack.");
            return;
        }

        if (reset)
        {
            var quests = Reset(owner, pack);
            Logger.Info($"[PACK] {character.Name} removed {pack.TemplateId} from {owner.Name}, quests given up: {string.Join(", ", quests)}");
            CommandManager.SendNormalText(this, messageOutput, $"Removed @ITEM_NAME({pack.TemplateId}) from {owner.Name}, {quests.Count} quest(s) given up.");
            return;
        }

        if (!PutDownBackpackEffect.LacksDropSkill(pack))
        {
            CommandManager.SendErrorText(this, messageOutput, $"@ITEM_NAME({pack.TemplateId}) can be put down with the Drop Trade Pack skill.");
            return;
        }

        if (PutDownBackpackEffect.PutDownWithoutOwnSkill(owner))
            CommandManager.SendNormalText(this, messageOutput, $"Put down @ITEM_NAME({pack.TemplateId}). It disappears after ten minutes.");
        else
            CommandManager.SendErrorText(this, messageOutput, "The pack cannot be put down at this place.");
    }

    /// <summary>
    /// Takes the pack away and gives up the quests that handed it out, so they can be accepted again
    /// </summary>
    internal static List<uint> Reset(Character owner, Item pack)
    {
        var quests = owner.Quests.ActiveQuests.Values
            .Where(quest => quest.Template.Components.Values.SelectMany(component => component.ActTemplates)
                .Any(act => act is QuestActSupplyItem supply && supply.ItemId == pack.TemplateId))
            .Select(quest => quest.TemplateId).ToList();
        foreach (var questId in quests)
            owner.Quests.DropQuest(questId, true);

        // Giving up the quest normally takes the pack along
        if (owner.Inventory.GetEquippedBySlot(EquipmentItemSlot.Backpack) == pack)
            owner.Inventory.Equipment.RemoveItem(ItemTaskType.Destroy, pack, true);

        return quests;
    }
}
