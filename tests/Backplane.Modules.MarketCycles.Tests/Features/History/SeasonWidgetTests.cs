using Backplane.Modules.MarketCycles.Features.History;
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
}
