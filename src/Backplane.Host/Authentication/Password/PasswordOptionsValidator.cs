using Backplane.Host.Dashboard;
using Microsoft.Extensions.Options;

namespace Backplane.Host.Authentication.Password;

/// <summary>Fails at startup, in every environment, when password sign-in is chosen but its user isn't configured.</summary>
internal sealed class PasswordOptionsValidator : IValidateOptions<BackplaneOptions>
{
    public ValidateOptionsResult Validate(string? name, BackplaneOptions options)
    {
        var password = options.Authentication.Password;
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(password.Username))
        {
            failures.Add("Backplane:Authentication:Password:Username is required.");
        }

        // Never include the value: it may be a real password someone pasted by mistake.
        if (string.IsNullOrWhiteSpace(password.PasswordHash))
        {
            failures.Add("Backplane:Authentication:Password:PasswordHash is required. Create one by running the host with the argument hash-password.");
        }
        else if (!PasswordHash.IsWellFormed(password.PasswordHash))
        {
            failures.Add("Backplane:Authentication:Password:PasswordHash is not a password hash. Create one by running the host with the argument hash-password.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
