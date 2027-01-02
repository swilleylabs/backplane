using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backplane.Data.MySql.Tests;

public sealed class MySqlModuleDataExtensionsTests
{
    [Theory]
    [InlineData("market-cycles")]
    [InlineData("Tasks")]
    [InlineData("my tasks")]
    [InlineData("tasks`")]
    [InlineData("tasks\n")]
    [InlineData("1tasks")]
    [InlineData("a2345678901234567890123456789012345678901")]
    public void AddMySqlModuleData_WithIdThatCannotNameATable_Throws(string moduleId)
    {
        var ex = Assert.Throws<ArgumentException>(() => Add(moduleId));

        Assert.Equal("moduleId", ex.ParamName);
    }

    [Theory]
    [InlineData("tasks")]
    [InlineData("my_tasks2")]
    [InlineData("a234567890123456789012345678901234567890")]
    public void AddMySqlModuleData_WithValidId_RegistersTheModule(string moduleId) =>
        Assert.Contains(Add(moduleId), service => service.ImplementationInstance is MySqlModuleData data && data.ModuleId == moduleId);

    [Fact]
    public void ConnectionString_WithoutDatabase_FailsNamingModuleAndConnection()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:main"] = "Server=localhost" })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() => MySqlModuleDataExtensions.ConnectionString(configuration, "sample", "main"));

        Assert.Contains("'main' of module 'sample' names no database", ex.Message, StringComparison.Ordinal);
    }

    private static ServiceCollection Add(string moduleId)
    {
        var services = new ServiceCollection();
        services.AddMySqlModuleData(new ConfigurationBuilder().Build(), moduleId, "main", typeof(MySqlModuleDataExtensionsTests).Assembly);
        return services;
    }
}
