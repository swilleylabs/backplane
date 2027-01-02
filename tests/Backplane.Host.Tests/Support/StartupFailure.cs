using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace Backplane.Host.Tests.Support;

internal static class StartupFailure
{
    /// <summary>Starts a host that is expected to fail, and returns the exception that stopped it.</summary>
    /// <remarks>
    /// Program runs on its own thread, and <c>RunAsync</c> disposes the host when startup fails. If that happens before the
    /// factory asks the host for its lifetime service, <c>CreateClient</c> throws <see cref="ObjectDisposedException"/> instead
    /// of the startup error. The host logs the startup error before it is disposed, so the log has it in either order.
    /// When nothing is logged, Program failed before <c>RunAsync</c>. The host is not disposed then, so the thrown exception is the real one.
    /// </remarks>
    public static Exception Capture(WebApplicationFactory<Program> factory)
    {
        var logs = new CapturingLoggerProvider();
        var capturing = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

        var thrown = Assert.ThrowsAny<Exception>(() => capturing.CreateClient());

        return logs.Exceptions.FirstOrDefault() ?? thrown;
    }
}
