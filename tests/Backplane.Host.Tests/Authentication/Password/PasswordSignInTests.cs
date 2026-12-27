using System.Net;
using System.Text.RegularExpressions;
using Backplane.Host.Authentication.Password;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace Backplane.Host.Tests.Authentication.Password;

public sealed partial class PasswordSignInTests
{
    private const string Username = "ada";
    private const string Password = "test-only-password";

    [Fact]
    public async Task Page_WhenAnonymous_RedirectsToLoginWithReturnUrl()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync(Path("/p/home"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login?ReturnUrl=%2Fp%2Fhome", response.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task LoginPage_WhenAnonymous_ShowsTheFormAndItsStylesheetLoads()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var html = await client.GetStringAsync(Path("/account/login"), TestContext.Current.CancellationToken);
        var stylesheet = await client.GetAsync(Path("/app.css"), TestContext.Current.CancellationToken);

        Assert.Contains("type=\"password\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/app.css\"", html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, stylesheet.StatusCode);
    }

    [Fact]
    public async Task SignIn_WithCorrectPassword_OpensTheDashboardAsThatUser()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await SignInAsync(client, Username, Password, "/p/second");
        var html = await client.GetStringAsync(Path("/"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/p/second", response.Headers.Location!.OriginalString);
        Assert.Contains($"{Username}</span>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Username, "wrong")]
    [InlineData(Username, "")]
    [InlineData("someone-else", Password)]
    public async Task SignIn_WithWrongCredentials_IsRejectedAndStaysSignedOut(string username, string password)
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await SignInAsync(client, username, password);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var home = await client.GetAsync(Path("/"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Wrong username or password.", html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.test/steal")]
    [InlineData("//evil.test")]
    [InlineData("/\\evil.test")]
    public async Task SignIn_WithNonLocalReturnUrl_GoesHome(string returnUrl)
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await SignInAsync(client, Username, Password, returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task SignIn_WithoutAntiforgeryToken_IsRejected()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        using var form = new FormUrlEncodedContent([new("username", Username), new("password", Password)]);

        var response = await client.PostAsync(Path("/account/login"), form, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(".AspNetCore.Cookies", SetCookies(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignIn_WhenBodyIsNotAForm_IsRejected()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        using var body = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync(Path("/account/login"), body, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SignIn_Cookie_IsSecureHttpOnlyAndLax()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var cookies = SetCookies(await SignInAsync(client, Username, Password));

        Assert.Matches("\\.AspNetCore\\.Cookies=[^\n]*secure[^\n]*samesite=lax[^\n]*httponly", cookies);
    }

    [Fact]
    public async Task Login_WhenAlreadySignedIn_GoesToTheReturnUrl()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        await SignInAsync(client, Username, Password);

        var response = await client.GetAsync(Path("/account/login?returnUrl=/p/second"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/p/second", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task SignOut_WhenSignedIn_EndsTheSession()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        await SignInAsync(client, Username, Password);
        var html = await client.GetStringAsync(Path("/"), TestContext.Current.CancellationToken);
        using var form = new FormUrlEncodedContent([new("__RequestVerificationToken", TokenIn(html))]);

        var signOut = await client.PostAsync(Path("/account/logout"), form, TestContext.Current.CancellationToken);
        var home = await client.GetAsync(Path("/"), TestContext.Current.CancellationToken);

        Assert.Equal("/", signOut.Headers.Location!.OriginalString);
        Assert.Equal("/account/login", home.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task Startup_InPasswordModeWithoutAUser_FailsNamingTheSettings()
    {
        await using var factory = CreateFactory(username: "", passwordHash: "");

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Backplane:Authentication:Password:Username", ex.ToString(), StringComparison.Ordinal);
        Assert.Contains("Backplane:Authentication:Password:PasswordHash", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Backplane:Authentication:Oidc", ex.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("None")]
    [InlineData("7")]
    public async Task Startup_WithUnknownMode_FailsNamingTheSetting(string mode)
    {
        await using var factory = CreateFactory(mode: mode);

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Backplane:Authentication:Mode", ex.ToString(), StringComparison.Ordinal);
    }

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string username, string password, string returnUrl = "/")
    {
        var html = await client.GetStringAsync(Path("/account/login"), TestContext.Current.CancellationToken);
        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", TokenIn(html)),
            new("username", username),
            new("password", password),
            new("returnUrl", returnUrl),
        ]);

        return await client.PostAsync(Path("/account/login"), form, TestContext.Current.CancellationToken);
    }

    private static string SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? string.Join('\n', values) : "";

    private static string TokenIn(string html) => AntiforgeryToken().Match(html).Groups[1].Value;

    private static Uri Path(string path) => new(path, UriKind.Relative);

    // https, because the client only sends the Secure session cookie back over it.
    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    // Production, with no OIDC settings: password mode must not need them.
    private static WebApplicationFactory<Program> CreateFactory(string username = Username, string? passwordHash = null, string mode = "Password") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting("Backplane:DashboardFile", "/nonexistent/password.yml");
            builder.UseSetting("Backplane:Authentication:Mode", mode);
            builder.UseSetting("Backplane:Authentication:Password:Username", username);
            builder.UseSetting("Backplane:Authentication:Password:PasswordHash", passwordHash ?? PasswordHash.Create(Password));
        });

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
