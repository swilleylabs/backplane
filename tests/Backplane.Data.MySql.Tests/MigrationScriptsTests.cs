namespace Backplane.Data.MySql.Tests;

public sealed class MigrationScriptsTests
{
    [Fact]
    public void Find_WithTwoDigitVersion_OrdersByNumberNotName()
    {
        var scripts = MigrationScripts.Find(typeof(MigrationScriptsTests).Assembly);

        Assert.Equal(["V1__Create_items.sql", "V2__Add_color.sql", "V10__Insert_last.sql"], scripts.Select(s => s.Name));
    }

    [Fact]
    public void Find_WithoutMigrations_NamesTheAssembly()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => MigrationScripts.Find(typeof(MigrationRunner).Assembly));

        Assert.Contains("Backplane.Data.MySql has no migrations", ex.Message, StringComparison.Ordinal);
    }
}
