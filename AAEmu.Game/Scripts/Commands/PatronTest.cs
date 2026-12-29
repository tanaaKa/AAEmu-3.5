using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Utils.Scripts;

namespace AAEmu.Game.Scripts.Commands;

/// <summary>
/// Shows the Patron status on the server and sends other payment values to the own client. Nothing is changed on the server.
/// </summary>
public class PatronTest : ICommand
{
    public string[] CommandNames { get; set; } = ["patrontest", "patron_test"];

    public void OnLoad()
    {
        CommandManager.Instance.Register(CommandNames, this);
    }

    public string GetCommandLineHelp()
    {
        return "[method] [location] [days left] [grade]";
    }

    public string GetCommandHelpText()
    {
        return "Shows your Patron status. With numbers it sends them to your own client, to find out what makes the Patron button light up.";
    }

    public void Execute(Character character, string[] args, IMessageOutput messageOutput)
    {
        var payment = character.Connection.Payment;
        if (args.Length == 0)
        {
            CommandManager.SendNormalText(this, messageOutput,
                $"Active {payment.PremiumState}, method {(int)payment.Method}, location {payment.Location}, days left {payment.RemainingSeconds / 86400}, grade {character.PremiumGrade}, buff {character.IsPatron}");
            return;
        }

        var values = new[] { (int)payment.Method, payment.Location, 1000, character.PremiumGrade };
        for (var i = 0; i < args.Length; i++)
        {
            if (i >= values.Length || !int.TryParse(args[i], out values[i]) || values[i] < 0 || values[i] > 20000)
            {
                CommandManager.SendErrorText(this, messageOutput, $"Use {GetCommandLineHelp()}");
                return;
            }
        }

        var grade = (byte)Math.Clamp(values[3], 1, 2);
        var now = DateTime.UtcNow;
        character.SendPacket(new SCUpdatePremiumPointPacket(grade - 1, (byte)(3 - grade), grade));
        character.SendPacket(new SCAccountInfoPacket(values[0], values[1], now.AddDays(-30), now.AddDays(values[2]), values[2] * 86400L));
        CommandManager.SendNormalText(this, messageOutput, $"Sent method {values[0]}, location {values[1]}, days left {values[2]}, grade {grade}");
    }
}
