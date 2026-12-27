using Backplane.Host.Dashboard;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Backplane.Host.Authentication;

/// <summary>Sign-in with any OpenID Connect provider.</summary>
internal sealed class OidcSignIn : ISignInMethod
{
    // The provider's scheme also ends the provider's session when it has an end-session endpoint.
    public IReadOnlyList<string> SignOutSchemes { get; } =
        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme];

    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<BackplaneOptions>, OidcOptionsValidator>();
        services.AddAuthentication().AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, _ => { });
        services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure<IOptions<BackplaneOptions>, IHostEnvironment>((options, backplane, environment) =>
                ConfigureOidc(options, backplane.Value.Authentication.Oidc, environment));
    }

    public void MapLogin(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(AuthenticationExtensions.LoginPath, (string? returnUrl) =>
                Results.Challenge(
                    new AuthenticationProperties { RedirectUri = LocalUrl.OrHome(returnUrl) },
                    [OpenIdConnectDefaults.AuthenticationScheme]))
            .AllowAnonymous();

    private static void ConfigureOidc(OpenIdConnectOptions options, OidcSettings settings, IHostEnvironment environment)
    {
        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.Authority = settings.Authority;
        options.ClientId = settings.ClientId;
        options.ClientSecret = settings.ClientSecret;

        // Authorization code flow with PKCE. The code comes back in the query string so the Lax
        // correlation cookies below are sent with the redirect.
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;

        // Tokens aren't kept in the cookie until a feature needs them.
        options.SaveTokens = false;

        // Without a saved id token there is no id_token_hint, so identify the client with client_id,
        // which RP-Initiated Logout 1.0 allows instead. Providers need it to accept post_logout_redirect_uri.
        options.Events.OnRedirectToIdentityProviderForSignOut = context =>
        {
            context.ProtocolMessage.ClientId = context.Options.ClientId;
            return Task.CompletedTask;
        };

        // Keep the provider's claim names (sub, name, ...) so nothing depends on a provider's mapping.
        options.MapInboundClaims = false;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.ClaimActions.MapUniqueJsonKey("preferred_username", "preferred_username");
        options.TokenValidationParameters.NameClaimType = UserDisplayName.SubjectClaim;

        options.Scope.Clear();
        foreach (var scope in settings.Scopes.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            options.Scope.Add(scope);
        }

        // A plain-http provider is for local development only.
        options.RequireHttpsMetadata = !environment.IsDevelopment();

        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.HttpOnly = true;
        options.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.HttpOnly = true;
    }
}
