using System.Net;
using Backplane.Abstractions;
using Backplane.Host.Tests.Support;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Backplane.Host.Tests;

public sealed class DashboardPageTests
{
    private const string Dashboard = """
        pages:
          - title: Home
            columns:
              - size: small
                widgets:
                  - type: test.echo
                    title: First
                    text: hello from echo
                  - type: test.throwing
                    title: Broken
              - size: full
                widgets:
                  - type: test.echo
                    text: still here
          - title: Second Page
            columns:
              - size: full
                widgets:
                  - type: test.echo
                    text: on the second page
        """;

    [Fact]
    public async Task Home_WithDashboard_ServesFirstPageWithWidgetsAndColumns()
    {
        var html = await GetAsync("/", Dashboard);

        Assert.Contains(">Home</h1>", html, StringComparison.Ordinal);
        Assert.Contains("hello from echo", html, StringComparison.Ordinal);
        Assert.Contains("column-small", html, StringComparison.Ordinal);
        Assert.Contains("column-full", html, StringComparison.Ordinal);
        Assert.Contains(">First<", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithSlug_ServesThatPage()
    {
        var html = await GetAsync("/p/second-page", Dashboard);

        Assert.Contains("on the second page", html, StringComparison.Ordinal);
        Assert.DoesNotContain("hello from echo", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithUnknownSlug_Returns404()
    {
        await using var factory = CreateFactory(DashboardFiles.Write(Dashboard));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/p/nope", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Not Found", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Home_WithMissingFile_NamesTheFileItLookedFor()
    {
        await using var factory = CreateFactory("/nonexistent/looked-for.yml");
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("No dashboard is configured", html, StringComparison.Ordinal);
        Assert.Contains("/nonexistent/looked-for.yml", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Navigation_WithDashboard_ListsPagesThenModuleItems()
    {
        var html = await GetAsync("/", Dashboard);

        var home = html.IndexOf("/p/home", StringComparison.Ordinal);
        var second = html.IndexOf("/p/second-page", StringComparison.Ordinal);
        var module = html.IndexOf("/test/tools", StringComparison.Ordinal);
        Assert.True(home >= 0 && home < second && second < module, "Expected pages in order, then module items.");
        Assert.Contains("Test tools", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ModulePage_IsServedInsideTheHostLayout()
    {
        var html = await GetAsync("/test/tools", Dashboard);

        Assert.Contains("Tools from a module", html, StringComparison.Ordinal);
        Assert.Contains("class=\"nav\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ModulePage_WhenAnonymous_IsNotServed()
    {
        await using var factory = CreateFactory(DashboardFiles.Write(Dashboard));
        using var client = factory.CreateClient();
        using var request = TestHost.Anonymous(HttpMethod.Get, "/test/tools");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Widget_WhenItThrows_ShowsErrorInItsTileAndRestOfPageRenders()
    {
        var html = await GetAsync("/", Dashboard);

        Assert.Contains("This widget failed to render.", html, StringComparison.Ordinal);
        Assert.Contains("hello from echo", html, StringComparison.Ordinal);
        Assert.Contains("still here", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_WithInvalidDashboard_Fails()
    {
        await using var factory = CreateFactory(DashboardFiles.Write("pages:\n  - title: A\n    columns:\n      - size: full\n        widgets:\n          - type: nope\n"));

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("unknown widget type 'nope'", ex.ToString(), StringComparison.Ordinal);
    }

    private static async Task<string> GetAsync(string path, string yaml)
    {
        await using var factory = CreateFactory(DashboardFiles.Write(yaml));
        using var client = factory.CreateClient();
        return await client.GetStringAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
    }

    private static WebApplicationFactory<Program> CreateFactory(string dashboardFile) =>
        TestHost.CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Backplane:DashboardFile", dashboardFile);
            builder.ConfigureTestServices(services => services.AddSingleton<IDashboardModule, TestModule>());
        });
}
