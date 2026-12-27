using System.Threading.RateLimiting;
using Backplane.Host.Dashboard;
using Microsoft.Extensions.Options;

namespace Backplane.Host.Authentication.Password;

internal sealed record PasswordAccepted(string Username);
internal sealed record PasswordRejected;
internal sealed record TooManyAttempts;

internal union CheckPasswordResult(PasswordAccepted, PasswordRejected, TooManyAttempts);

/// <summary>Checks a sign-in attempt against the configured user, limiting how often each client can try.</summary>
internal sealed class CheckPassword(IOptions<BackplaneOptions> options, ILogger<CheckPassword> logger) : IDisposable
{
    public const int AttemptsPerMinute = 10;

    private readonly PartitionedRateLimiter<string> _attempts = PartitionedRateLimiter.Create<string, string>(client =>
        RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = AttemptsPerMinute,
            Window = TimeSpan.FromMinutes(1),
        }));

    public CheckPasswordResult Check(string? username, string? password, string client)
    {
        using var lease = _attempts.AttemptAcquire(client);
        if (!lease.IsAcquired)
        {
            logger.LogWarning("A sign-in attempt was refused: too many attempts from one client");
            return new TooManyAttempts();
        }

        var settings = options.Value.Authentication.Password;

        // Startup validation guarantees both settings. The hash is checked even when the username is wrong,
        // so the response time doesn't reveal which one was.
        var passwordMatches = PasswordHash.Matches(settings.PasswordHash!, password ?? "");
        var usernameMatches = string.Equals(username, settings.Username, StringComparison.OrdinalIgnoreCase);
        if (!passwordMatches || !usernameMatches)
        {
            logger.LogWarning("A sign-in attempt failed: wrong username or password");
            return new PasswordRejected();
        }

        return new PasswordAccepted(settings.Username!);
    }

    public void Dispose() => _attempts.Dispose();
}
