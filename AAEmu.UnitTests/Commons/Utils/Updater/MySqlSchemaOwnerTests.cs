using AAEmu.Commons.Utils.Updater;

namespace AAEmu.UnitTests.Commons.Utils.Updater;

public class MySqlSchemaOwnerTests
{
    // Every journal of a 1.2 server holds these names, and 3.5 lists them in its own baseline too
    private static readonly HashSet<string> s_oldLoginJournal = ["2026-03-14_aaemu_login_users.sql", "2026-03-15_aaemu_login_user_2fa.sql"];
    private static readonly HashSet<string> s_oldGameJournal = ["2026-03-15_aaemu_game_crime.sql", "2026-07-03_aaemu_game_crime2_b.sql"];

    [Test]
    public async Task BelongsHere_LoginDatabaseOfTheOldServer_IsRefused()
    {
        await Assert.That(MySqlSchemaOwner.BelongsHere("aaemu_login", s_oldLoginJournal, hasSuccessorLevels: false)).IsFalse();
    }

    [Test]
    public async Task BelongsHere_GameDatabaseOfTheOldServer_IsRefused()
    {
        await Assert.That(MySqlSchemaOwner.BelongsHere("aaemu_game", s_oldGameJournal, hasSuccessorLevels: false)).IsFalse();
    }

    [Test]
    [Arguments("aaemu_login")]
    [Arguments("aaemu_game")]
    public async Task BelongsHere_MarkedDatabase_IsAccepted(string moduleName)
    {
        HashSet<string> journal = [.. s_oldLoginJournal, .. s_oldGameJournal, MySqlSchemaOwner.OwnerRecord];

        await Assert.That(MySqlSchemaOwner.BelongsHere(moduleName, journal, hasSuccessorLevels: false)).IsTrue();
    }

    [Test]
    public async Task BelongsHere_UnmarkedGameDatabaseWithSuccessorLevels_IsAccepted()
    {
        await Assert.That(MySqlSchemaOwner.BelongsHere("aaemu_game", s_oldGameJournal, hasSuccessorLevels: true)).IsTrue();
    }
}
