using System.Net;
using System.Text.RegularExpressions;
using Backplane.Host.Tests.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Backplane.Host.Tests.Authentication;

public sealed partial class SignInTests
{
    private static readonly string[] _anonymousPaths = ["/alive", "/health", "/account/login", "app.css"];

    [Fact]
    public async Task Page_WhenAnonymous_IsChallenged()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();
        using var request = TestHost.Anonymous(HttpMethod.Get, "/");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Page_WhenAuthenticated_Renders()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Page_WithRealCookieScheme_RedirectsToLoginWithReturnUrl()
    {
        await using var factory = CreateOidcFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri("/p/home", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", response.Headers.Location!.AbsolutePath);
        Assert.Contains("ReturnUrl=%2Fp%2Fhome", response.Headers.Location.Query, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/alive", HttpStatusCode.OK)]
    [InlineData("/version", HttpStatusCode.Unauthorized)]
    public async Task Endpoint_WhenAnonymous_FollowsItsPolicy(string path, HttpStatusCode expected)
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();
        using var request = TestHost.Anonymous(HttpMethod.Get, path);

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task VersionEndpoint_WhenAuthenticated_ReturnsOk()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/version", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Endpoints_ExceptTheAnonymousOnes_RequireSignIn()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();

        var fallback = await factory.Services.GetRequiredService<IAuthorizationPolicyProvider>().GetFallbackPolicyAsync();
        var endpoints = factory.Services.GetServices<EndpointDataSource>().SelectMany(source => source.Endpoints).ToArray();
        var anonymous = endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? endpoint.DisplayName)
            .Where(path => !_anonymousPaths.Contains(path))
            .ToArray();

        Assert.NotNull(fallback);
        Assert.Contains(fallback.Requirements, requirement => requirement is Microsoft.AspNetCore.Authorization.Infrastructure.DenyAnonymousAuthorizationRequirement);
        Assert.NotEmpty(endpoints);
        Assert.Empty(anonymous);
    }

    [Fact]
    public async Task Layout_WhenSignedIn_ShowsDisplayNameAndSignOutForm()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("Test User", html, StringComparison.Ordinal);
        Assert.Contains("action=\"/account/logout\"", html, StringComparison.Ordinal);
        Assert.Matches(AntiforgeryField(), html);
    }

    [Fact]
    public async Task Logout_WithoutAntiforgeryToken_IsRejected()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync(new Uri("/account/logout", UriKind.Relative), new FormUrlEncodedContent([]), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logout_WithGet_IsNotAllowed()
    {
        await using var factory = TestHost.CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/account/logout", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.test/steal")]
    [InlineData("//evil.test")]
    [InlineData("/\\evil.test")]
    [InlineData("javascript:alert(1)")]
    public async Task Login_WithNonLocalReturnUrl_IgnoresIt(string returnUrl)
    {
        Assert.Equal("/", await RedirectUriAfterLoginAsync(returnUrl));
    }

    [Fact]
    public async Task Login_WithLocalReturnUrl_KeepsIt()
    {
        Assert.Equal("/p/second", await RedirectUriAfterLoginAsync("/p/second"));
    }

    [Fact]
    public async Task Cookies_AreSecureHttpOnlyAndLax()
    {
        await using var factory = CreateOidcFactory();
        _ = factory.Server;

        var cookie = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var oidc = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);

        foreach (var builder in new[] { cookie.Cookie, oidc.CorrelationCookie, oidc.NonceCookie })
        {
            Assert.Equal(CookieSecurePolicy.Always, builder.SecurePolicy);
            Assert.True(builder.HttpOnly);
            Assert.Equal(SameSiteMode.Lax, builder.SameSite);
        }
    }

    [Fact]
    public async Task Oidc_UsesCodeFlowWithPkceAndKeepsNoTokens()
    {
        await using var factory = CreateOidcFactory();
        _ = factory.Server;

        var oidc = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);

        Assert.Equal(OpenIdConnectResponseType.Code, oidc.ResponseType);
        Assert.True(oidc.UsePkce);
        Assert.False(oidc.SaveTokens);
        Assert.Equal("https://idp.example.test/realms/test", oidc.Authority);
        Assert.Equal(["openid", "profile", "email"], oidc.Scope);
    }

    [Fact]
    public async Task SignOut_RedirectToProvider_IncludesClientId()
    {
        await using var factory = CreateOidcFactory();
        _ = factory.Server;

        var oidc = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
        var scheme = new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler));
        var context = new RedirectContext(new DefaultHttpContext(), scheme, oidc, new AuthenticationProperties())
        {
            ProtocolMessage = new OpenIdConnectMessage(),
        };

        await oidc.Events.RedirectToIdentityProviderForSignOut(context);

        Assert.Equal(oidc.ClientId, context.ProtocolMessage.ClientId);
        Assert.False(string.IsNullOrEmpty(oidc.ClientId));
    }

    private static async Task<string?> RedirectUriAfterLoginAsync(string returnUrl)
    {
        await using var factory = CreateOidcFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl), UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var state = Regex.Match(response.Headers.Location!.Query, "[?&]state=([^&]+)").Groups[1].Value;
        var oidc = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
        return oidc.StateDataFormat.Unprotect(Uri.UnescapeDataString(state))?.RedirectUri;
    }

    // The real cookie and OIDC schemes, with the provider's metadata supplied so no network is needed.
    private static WebApplicationFactory<Program> CreateOidcFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Backplane:DashboardFile", "/nonexistent/signin.yml");
            TestHost.UseOidcSettings(builder);
            builder.ConfigureTestServices(services => services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(new OpenIdConnectConfiguration
                {
                    Issuer = "https://idp.example.test/realms/test",
                    AuthorizationEndpoint = "https://idp.example.test/realms/test/auth",
                })));
        });

    [GeneratedRegex("name=\"__RequestVerificationToken\"")]
    private static partial Regex AntiforgeryField();
}
