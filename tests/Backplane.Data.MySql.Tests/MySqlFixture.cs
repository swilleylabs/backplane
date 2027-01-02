using Backplane.Data.MySql.Tests;
using Backplane.Testing;

[assembly: AssemblyFixture(typeof(MySqlFixture))]

namespace Backplane.Data.MySql.Tests;

/// <summary>One MySQL container for the whole test assembly.</summary>
public sealed class MySqlFixture : IAsyncLifetime
{
    public MySqlServer Server { get; private set; } = null!; // Set before any test runs.

    public async ValueTask InitializeAsync() => Server = await MySqlServer.StartAsync();

    public ValueTask DisposeAsync() => Server.DisposeAsync();
}
