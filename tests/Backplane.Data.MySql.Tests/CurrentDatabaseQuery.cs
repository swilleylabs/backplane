using ElementSql.Interfaces;

namespace Backplane.Data.MySql.Tests;

internal sealed class CurrentDatabaseQuery : IQuery<CurrentDatabase>
{
    public string QueryText => "SELECT DATABASE() AS Name";

    public Dictionary<string, object> Parameters => [];
}

internal sealed record CurrentDatabase : QueryBase
{
    public required string Name { get; init; }
}
