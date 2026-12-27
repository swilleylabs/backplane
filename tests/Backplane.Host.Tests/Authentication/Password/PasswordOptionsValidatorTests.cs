using Backplane.Host.Authentication.Password;
using Backplane.Host.Dashboard;
using Microsoft.Extensions.Options;

namespace Backplane.Host.Tests.Authentication.Password;

public sealed class PasswordOptionsValidatorTests
{
    [Fact]
    public void Validate_WithUsernameAndHash_Succeeds()
    {
        Assert.True(Validate("ada", PasswordHash.Create("test-only-password")).Succeeded);
    }

    [Theory]
    [InlineData("plain-text-password")]
    [InlineData("cGxhaW4=")]
    public void Validate_WhenHashIsNotAHash_FailsWithoutRepeatingTheValue(string value)
    {
        var result = Validate("ada", value);

        Assert.True(result.Failed);
        Assert.Contains("Backplane:Authentication:Password:PasswordHash", result.FailureMessage, StringComparison.Ordinal);
        Assert.DoesNotContain(value, result.FailureMessage, StringComparison.Ordinal);
    }

    private static ValidateOptionsResult Validate(string username, string hash) =>
        new PasswordOptionsValidator().Validate(null, new BackplaneOptions
        {
            Authentication = new AuthenticationSettings { Password = new PasswordSettings { Username = username, PasswordHash = hash } },
        });
}
