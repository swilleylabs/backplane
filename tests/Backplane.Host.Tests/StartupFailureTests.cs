using Backplane.Host.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Backplane.Host.Tests;

public sealed class StartupFailureTests
{
    [Fact]
    public async Task Capture_WhenHostIsDisposedBeforeTheFactoryStartsIt_ReturnsTheStartupError()
    {
        await using var factory = new SlowFactory();

        var ex = StartupFailure.Capture(factory);

        Assert.Contains("unknown widget type 'nope'", ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Always loses the race with the failing host: it starts the host only after the host has been disposed.</summary>
    private sealed class SlowFactory : WebApplicationFactory<Program>
    {
        private readonly DisposalSignal _hostDisposed = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            TestHost.UseOidcSettings(builder);
            builder.UseSetting("Backplane:DashboardFile", DashboardFiles.Write("pages:\n  - title: A\n    columns:\n      - size: full\n        widgets:\n          - type: nope\n"));

            // A logger provider exists as soon as the host is built. Registering it through a factory makes the container dispose it with the host.
            builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(_ => _hostDisposed));
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var host = builder.Build();
            Assert.True(_hostDisposed.Wait(TimeSpan.FromSeconds(30)), "The host was not disposed after its startup failed.");
            host.Start();
            return host;
        }
    }

    private sealed class DisposalSignal : ILoggerProvider
    {
        private readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool Wait(TimeSpan timeout) => _disposed.Task.Wait(timeout);

        public ILogger CreateLogger(string categoryName) => NullLogger.Instance;

        public void Dispose() => _disposed.TrySetResult();
    }
}
