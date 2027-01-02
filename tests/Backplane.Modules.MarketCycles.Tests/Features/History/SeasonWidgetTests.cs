using Backplane.Modules.MarketCycles.Features.History;
using Backplane.Modules.MarketCycles.Tests.Support;
using Bunit;
using Microsoft.Extensions.Options;
using TestContext = Xunit.TestContext;

namespace Backplane.Modules.MarketCycles.Tests.Features.History;

public sealed class SeasonWidgetTests
{
    [Fact]
    public async Task Widget_WhenTheModuleIsOff_SaysHowToTurnItOn()
    {
        var settings = new SeasonWidgetSettings();
        var loader = new SeasonWidgetLoader(Options.Create(new MarketCyclesOptions()), storage: null);
        await using var context = new BunitContext();

        var data = await loader.LoadAsync(settings, TestContext.Current.CancellationToken);
        var widget = context.Render<SeasonWidget>(parameters => parameters.Add(w => w.Settings, settings).Add(w => w.Data, data));

        Assert.False(data.IsEmpty); // The host would otherwise show its own empty state instead.
        Assert.Contains("module is turned off", widget.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Widget_WithAReading_ShowsTheSeasonAndItsChange()
    {
        var reading = new SeasonReading(new DateOnly(2026, 11, 20), Seed.Autumn, new DateOnly(2026, 11, 2), new TrendPoint(new DateOnly(2026, 10, 21), Seed.Summer));
        await using var context = new BunitContext();

        var widget = context.Render<SeasonWidget>(parameters => parameters
            .Add(w => w.Settings, new SeasonWidgetSettings())
            .Add(w => w.Data, new SeasonWidgetData(reading)));

        Assert.Equal("Mid autumn", widget.Find(".season").TextContent);
        Assert.Equal(["0", "-40", "+30", "+10"], widget.FindAll("li .number.note").Select(change => change.TextContent));
        Assert.Contains("Change in points since 2026-10-21", widget.Markup, StringComparison.Ordinal);
    }
}
