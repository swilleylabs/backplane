namespace Backplane.Modules.MarketCycles.Features.History;

internal static class Sampling
{
    /// <summary>At most <paramref name="max"/> evenly spaced items, always with the first and the last.</summary>
    public static IReadOnlyList<T> Thin<T>(IReadOnlyList<T> items, int max) =>
        items.Count <= max
            ? items
            : [.. Enumerable.Range(0, max).Select(i => items[(int)Math.Round(i * (items.Count - 1) / (max - 1.0))])];
}
