using Backplane.Host.Authentication.Password;
using Backplane.Host.Dashboard;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Backplane.Host.Authentication;

internal static class AuthenticationExtensions
{
    public const string LoginPath = "/account/login";
    public const string LogoutPath = "/account/logout";

    /// <summary>
    /// Cookie sign-in with the configured method, and a fallback policy that requires a signed-in
    /// user for everything that doesn't opt out.
    /// </summary>
    public static WebApplicationBuilder AddBackplaneAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                // Challenges land here with ?ReturnUrl=..., which the login endpoint checks before using.
                options.LoginPath = LoginPath;
                options.LogoutPath = LogoutPath;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
            });

        // Read before the options exist because it decides what gets registered: the OIDC handler runs on
        // every request and fails without a provider, so it can't be registered and left unused.
        var settings = builder.Configuration.GetSection("Backplane:Authentication").Get<AuthenticationSettings>() ?? new();
        var method = MethodFor(settings.Mode);
        method.AddServices(builder.Services);
        builder.Services.AddSingleton(method);

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddCascadingAuthenticationState();

        return builder;
    }

    /// <summary>Maps sign-in and sign-out. Sign-in is anonymous by necessity. Sign-out is a POST with antiforgery.</summary>
    public static WebApplication MapAccountEndpoints(this WebApplication app)
    {
        app.Services.GetRequiredService<ISignInMethod>().MapLogin(app);

        app.MapPost(LogoutPath, async (HttpContext context, IAntiforgery antiforgery, ISignInMethod method) =>
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.BadRequest();
            }

            return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" }, [.. method.SignOutSchemes]);
        });

        return app;
    }

    private static ISignInMethod MethodFor(AuthenticationMode mode) => mode switch
    {
        AuthenticationMode.Oidc => new OidcSignIn(),
        AuthenticationMode.Password => new PasswordSignIn(),
        _ => throw new InvalidOperationException($"Backplane:Authentication:Mode has '{mode}', which is not Oidc or Password."),
    };
}
