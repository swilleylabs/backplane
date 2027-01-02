using Backplane.Modules.MarketCycles.Features.History;

namespace Backplane.Modules.MarketCycles.Tests.Features.History;

public sealed class SamplingTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(60, 60)]
    [InlineData(1000, 60)]
    public void Thin_KeepsAtMostTheMaximum(int count, int expected) =>
        Assert.Equal(expected, Sampling.Thin([.. Enumerable.Range(0, count)], 60).Distinct().Count());

    [Fact]
    public void Thin_KeepsTheFirstAndTheLast()
    {
        var thinned = Sampling.Thin([.. Enumerable.Range(0, 1000)], 60);

        Assert.Equal((0, 999), (thinned[0], thinned[^1]));
    }
}
