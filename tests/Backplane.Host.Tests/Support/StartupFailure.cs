using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace Backplane.Host.Tests.Support;

internal static class StartupFailure
{
    /// <summary>Starts a host that is expected to fail, and returns an exception whose text includes the startup error.</summary>
    /// <remarks>
    /// Program runs on its own thread, and <c>RunAsync</c> disposes the host when startup fails. If that happens before the
    /// factory asks the host for its lifetime service, <c>CreateClient</c> throws <see cref="ObjectDisposedException"/> instead
    /// of the startup error. The host logs the startup error before it is disposed, so in that case
    /// the result also holds every logged exception. Any other thrown exception is the startup error itself.
    /// </remarks>
    public static Exception Capture(WebApplicationFactory<Program> factory)
    {
        var logs = new CapturingLoggerProvider();
        var capturing = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

        var thrown = Assert.ThrowsAny<Exception>(() => capturing.CreateClient());

        return thrown is ObjectDisposedException ? new AggregateException([thrown, .. logs.Exceptions]) : thrown;
    }
}
