namespace AAEmu.Game.Models.Tasks.Mate;

/// <summary>
/// Keeps the fight of a pet going, it runs only while the pet has an order or looks for enemies
/// </summary>
public class MateFightTask(Game.Units.Mate mate) : Task
{
    public override void Execute()
    {
        mate.FightStep();
    }
}
