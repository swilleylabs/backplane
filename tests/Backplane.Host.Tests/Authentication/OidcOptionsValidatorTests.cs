using Backplane.Host.Authentication;
using Backplane.Host.Dashboard;
using Backplane.Host.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace Backplane.Host.Tests.Authentication;

public sealed class OidcOptionsValidatorTests
{
    private static readonly OidcSettings _complete = new() { Authority = "https://idp.example.test", ClientId = "backplane", ClientSecret = "s" };

    [Fact]
    public void Validate_WithCompleteSettings_Succeeds()
    {
        Assert.True(Validate(_complete, Environments.Production).Succeeded);
    }

    [Theory]
    [InlineData(null, "backplane", "s", "Authority")]
    [InlineData("https://idp.example.test", null, "s", "ClientId")]
    [InlineData("https://idp.example.test", "backplane", " ", "ClientSecret")]
    [InlineData("http://idp.example.test", "backplane", "s", "Authority")]
    public void Validate_OutsideDevelopment_NamesTheBadSetting(string? authority, string? clientId, string? secret, string setting)
    {
        var result = Validate(new OidcSettings { Authority = authority, ClientId = clientId, ClientSecret = secret }, Environments.Production);

        Assert.True(result.Failed);
        Assert.Contains($"Backplane:Authentication:Oidc:{setting}", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_InDevelopment_AllowsMissingSettings()
    {
        Assert.True(Validate(new OidcSettings(), Environments.Development).Succeeded);
    }

    [Fact]
    public async Task Startup_InProductionWithoutOidc_FailsNamingTheSettings()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting("Backplane:DashboardFile", "/nonexistent/production.yml");
        });

        var ex = StartupFailure.Capture(factory);

        Assert.Contains("Backplane:Authentication:Oidc:Authority", ex.ToString(), StringComparison.Ordinal);
        Assert.Contains("Backplane:Authentication:Oidc:ClientId", ex.ToString(), StringComparison.Ordinal);
        Assert.Contains("Backplane:Authentication:Oidc:ClientSecret", ex.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_InDevelopmentWithoutOidc_Starts()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("Backplane:DashboardFile", "/nonexistent/development.yml"));

        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }

    [Theory]
    [InlineData("name", "preferred_username", "email", "Ada Lovelace")]
    [InlineData(null, "ada", "ada@example.test", "ada")]
    [InlineData(null, null, "ada@example.test", "ada@example.test")]
    [InlineData(null, null, null, "user-1")]
    public void DisplayName_FallsBackThroughTheClaims(string? name, string? username, string? email, string expected)
    {
        var claims = new List<System.Security.Claims.Claim> { new("sub", "user-1") };
        if (name is not null)
        { claims.Add(new("name", "Ada Lovelace")); }
        if (username is not null)
        { claims.Add(new("preferred_username", username)); }
        if (email is not null)
        { claims.Add(new("email", email)); }

        var user = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(claims, "test"));

        Assert.Equal(expected, UserDisplayName.For(user));
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/p/home?x=1", "/p/home?x=1")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("https://evil.test", "/")]
    [InlineData("//evil.test", "/")]
    public void LocalUrl_AcceptsOnlyPathsOnThisSite(string? url, string expected)
    {
        Assert.Equal(expected, LocalUrl.OrHome(url));
    }

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(OidcSettings oidc, string environment) =>
        new OidcOptionsValidator(new FakeEnvironment(environment))
            .Validate(null, new BackplaneOptions { Authentication = new AuthenticationSettings { Oidc = oidc } });

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "/";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
