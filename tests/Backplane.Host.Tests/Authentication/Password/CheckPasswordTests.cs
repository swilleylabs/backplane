using Backplane.Host.Authentication.Password;
using Backplane.Host.Dashboard;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Backplane.Host.Tests.Authentication.Password;

public sealed class CheckPasswordTests
{
    private const string Password = "test-only-password";

    [Fact]
    public void Check_WithCorrectPassword_ReturnsTheConfiguredUsername()
    {
        using var checkPassword = Create();

        var result = checkPassword.Check("ADA", Password, "client");

        Assert.True(result is PasswordAccepted { Username: "ada" });
    }

    [Theory]
    [InlineData("ada", "wrong")]
    [InlineData("ada", null)]
    [InlineData("eve", Password)]
    [InlineData(null, Password)]
    public void Check_WithWrongOrMissingCredentials_IsRejected(string? username, string? password)
    {
        using var checkPassword = Create();

        Assert.True(checkPassword.Check(username, password, "client") is PasswordRejected);
    }

    [Fact]
    public void Check_AfterTooManyAttempts_RefusesThatClientOnly()
    {
        using var checkPassword = Create();
        Assert.All(
            Enumerable.Range(0, CheckPassword.AttemptsPerMinute),
            _ => Assert.True(checkPassword.Check("ada", "wrong", "attacker") is PasswordRejected));

        Assert.True(checkPassword.Check("ada", Password, "attacker") is TooManyAttempts);
        Assert.True(checkPassword.Check("ada", Password, "owner") is PasswordAccepted);
    }

    private static CheckPassword Create() =>
        new(
            Options.Create(new BackplaneOptions
            {
                Authentication = new AuthenticationSettings
                {
                    Mode = AuthenticationMode.Password,
                    Password = new PasswordSettings { Username = "ada", PasswordHash = PasswordHash.Create(Password) },
                },
            }),
            NullLogger<CheckPassword>.Instance);
}
