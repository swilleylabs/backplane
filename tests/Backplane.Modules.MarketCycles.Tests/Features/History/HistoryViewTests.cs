using Backplane.Modules.MarketCycles.Features.History;
using Backplane.Modules.MarketCycles.Tests.Support;
using Bunit;
using ElementSql.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using TestContext = Xunit.TestContext;

namespace Backplane.Modules.MarketCycles.Tests.Features.History;

[Trait("Category", "Integration")]
public sealed class HistoryViewTests(MySqlFixture mysql) : IAsyncLifetime
{
    private static readonly DateOnly _monday = new(2026, 11, 16);
    private readonly BunitContext _context = new();
    private IStorageManager _storage = null!; // Set in InitializeAsync.

    public async ValueTask InitializeAsync()
    {
        _storage = await mysql.CreateStorageAsync(TestContext.Current.CancellationToken);
        _context.Services.AddSingleton(new LoadHistory(_storage));
    }

    public ValueTask DisposeAsync() => _context.DisposeAsync();

    [Fact]
    public async Task HistoryView_WithoutRuns_SaysSo()
    {
        var view = await RenderAsync(null);

        Assert.Contains("There are no runs yet", view.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HistoryView_ForADayBeforeTheFirstRun_LinksToTheFirstRun()
    {
        await Seed.RunAsync(_storage, _monday, Seed.Autumn, ["AAA"]);

        var view = await RenderAsync(_monday.AddDays(-7));

        Assert.Contains("There is no run on or before 2026-11-09", view.Markup, StringComparison.Ordinal);
        Assert.Equal("/marketcycles?on=2026-11-16&range=90d", view.Find("a").GetAttribute("href"));
    }

    [Fact]
    public async Task HistoryView_WithOneRun_RendersWithoutAPeriodToCompare()
    {
        await Seed.RunAsync(_storage, _monday, Seed.Autumn, ["AAA"]);

        var view = await RenderAsync(null);

        Assert.Equal("Mid autumn", view.Find(".season").TextContent);
        Assert.Contains("There is one run in this period", view.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HistoryView_WithSeveralRuns_ShowsChangesAndLinksToEarlierDays()
    {
        await Seed.RunAsync(_storage, _monday, Seed.Summer, ["AAA"]);
        await Seed.RunAsync(_storage, _monday.AddDays(1), Seed.Autumn, ["BBB"]);

        var view = await RenderAsync(null);

        Assert.Equal("Summermid-cycle", string.Concat(view.Find(".phases tbody tr:nth-child(2) td").TextContent.Where(c => !char.IsWhiteSpace(c))));
        Assert.Equal("-40", view.Find(".phases tbody tr:nth-child(2) td:nth-child(3)").TextContent);
        Assert.Equal("/marketcycles?on=2026-11-16&range=90d", view.Find(".days a").GetAttribute("href"));
        Assert.Contains("Left the list since the run before:</strong> AAA", view.Markup, StringComparison.Ordinal);
        Assert.Contains("BBB &lt;Inc&gt;", view.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HistoryView_WhenALoadSucceedsAfterAFailedOne_ShowsTheHistory()
    {
        await Seed.RunAsync(_storage, _monday, Seed.Autumn, ["AAA"]);
        var storage = Substitute.For<IStorageManager>();
        storage.StartSessionAsync(Arg.Any<string>()).Returns(_ => throw new TimeoutException("no database"), call => _storage.StartSessionAsync(call.Arg<string>()));
        _context.Services.AddSingleton(new LoadHistory(storage));
        var view = await RenderAsync(null);
        Assert.Contains("The history couldn't be loaded", view.Markup, StringComparison.Ordinal);

        view.Render(p => p.Add(v => v.RangeKey, "30d"));

        await view.WaitForAssertionAsync(() => Assert.Equal("Mid autumn", view.Find(".season").TextContent), TimeSpan.FromSeconds(10));
        Assert.DoesNotContain("couldn't be loaded", view.Markup, StringComparison.Ordinal);
    }

    private async Task<IRenderedComponent<HistoryView>> RenderAsync(DateOnly? on)
    {
        var view = _context.Render<HistoryView>(p => p.Add(v => v.On, on));
        await view.WaitForAssertionAsync(() => Assert.DoesNotContain("Loading…", view.Markup, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        return view;
    }
}
