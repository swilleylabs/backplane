using ElementSql;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Tests.Support;

internal static class Rows
{
    public static async Task<IReadOnlyList<T>> AllAsync<T>(this IStorageManager storage)
        where T : EntityBase<ulong>
    {
        using var session = await storage.StartSessionAsync(MarketCyclesModule.ModuleId);
        return [.. (await session.WhereAsync<T>(row => row.Id > 0)).OrderBy(row => row.Id)];
    }
}
