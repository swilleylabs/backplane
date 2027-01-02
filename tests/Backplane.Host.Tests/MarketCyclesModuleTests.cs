using Backplane.Host.Tests.Support;

namespace Backplane.Host.Tests;

/// <summary>The module ships turned off, and must not get in the way of a host that doesn't use it.</summary>
public sealed class MarketCyclesModuleTests
{
    [Fact]
    public async Task Host_WithTheModuleOff_StartsWithoutADatabase()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
    }

    [Theory]
    [InlineData(null, "FredApiKey is required")]
    [InlineData("test-key", "needs the connection string 'backplane'")]
    public async Task Host_WithTheModuleOnButNotSetUp_RefusesToStart(string? key, string message)
    {
        await using var factory = TestHost.CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Modules:MarketCycles:Enabled", "true");
            builder.UseSetting("Modules:MarketCycles:FredApiKey", key);
        });

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains(message, ex.ToString(), StringComparison.Ordinal);
    }
}
