using Backplane.Host.Dashboard;
using Microsoft.Extensions.Options;

namespace Backplane.Host.Authentication;

/// <summary>
/// Fails at startup, naming each missing setting, when sign-in isn't configured. Development skips this
/// so the app can start without a provider. There is no setting that turns sign-in off.
/// </summary>
internal sealed class OidcOptionsValidator(IHostEnvironment environment) : IValidateOptions<BackplaneOptions>
{
    public ValidateOptionsResult Validate(string? name, BackplaneOptions options)
    {
        if (environment.IsDevelopment())
        {
            return ValidateOptionsResult.Success;
        }

        var oidc = options.Authentication.Oidc;
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(oidc.Authority))
        {
            failures.Add("Backplane:Authentication:Oidc:Authority is required. Set it to your OIDC provider's issuer URL, or set Backplane:Authentication:Mode to Password to sign in without a provider.");
        }
        else if (!Uri.TryCreate(oidc.Authority, UriKind.Absolute, out var authority) || authority.Scheme != Uri.UriSchemeHttps)
        {
            failures.Add("Backplane:Authentication:Oidc:Authority must be an absolute https URL.");
        }

        if (string.IsNullOrWhiteSpace(oidc.ClientId))
        {
            failures.Add("Backplane:Authentication:Oidc:ClientId is required.");
        }

        if (string.IsNullOrWhiteSpace(oidc.ClientSecret))
        {
            failures.Add("Backplane:Authentication:Oidc:ClientSecret is required. Set it with the environment variable Backplane__Authentication__Oidc__ClientSecret.");
        }

        if (string.IsNullOrWhiteSpace(oidc.Scopes))
        {
            failures.Add("Backplane:Authentication:Oidc:Scopes must not be empty.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
