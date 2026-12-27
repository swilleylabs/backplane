using System.Security.Claims;
using Backplane.Host.Dashboard;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Backplane.Host.Authentication.Password;

/// <summary>Sign-in for one user, whose username and password hash come from configuration.</summary>
internal sealed class PasswordSignIn : ISignInMethod
{
    public IReadOnlyList<string> SignOutSchemes { get; } = [CookieAuthenticationDefaults.AuthenticationScheme];

    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<BackplaneOptions>, PasswordOptionsValidator>();
        services.AddSingleton<CheckPassword>();
    }

    public void MapLogin(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(AuthenticationExtensions.LoginPath, (string? returnUrl, ClaimsPrincipal user) =>
                user.Identity?.IsAuthenticated == true
                    ? Results.LocalRedirect(LocalUrl.OrHome(returnUrl))
                    : Form(returnUrl))
            .AllowAnonymous();

        endpoints.MapPost(AuthenticationExtensions.LoginPath, SignInAsync).AllowAnonymous();
    }

    private static async Task<IResult> SignInAsync(HttpContext context, IAntiforgery antiforgery, CheckPassword checkPassword)
    {
        if (!context.Request.HasFormContentType)
        {
            return Form(null, "Enter your username and password.", StatusCodes.Status400BadRequest);
        }

        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        string? returnUrl = form["returnUrl"];

        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            return Form(returnUrl, "The form expired. Try again.", StatusCodes.Status400BadRequest);
        }

        var client = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return checkPassword.Check(form["username"], form["password"], client) switch
        {
            PasswordAccepted accepted => Results.SignIn(
                PrincipalFor(accepted.Username),
                new AuthenticationProperties { RedirectUri = LocalUrl.OrHome(returnUrl) },
                CookieAuthenticationDefaults.AuthenticationScheme),
            PasswordRejected => Form(returnUrl, "Wrong username or password.", StatusCodes.Status401Unauthorized),
            TooManyAttempts => Form(returnUrl, "Too many attempts. Wait a minute, then try again.", StatusCodes.Status429TooManyRequests),
        };
    }

    // The same claim names an OIDC provider sends, so the rest of the app can't tell the difference.
    private static ClaimsPrincipal PrincipalFor(string username) =>
        new(new ClaimsIdentity(
            [new Claim(UserDisplayName.SubjectClaim, username), new Claim("name", username)],
            CookieAuthenticationDefaults.AuthenticationScheme,
            UserDisplayName.SubjectClaim,
            ClaimTypes.Role));

    private static RazorComponentResult<LoginPage> Form(string? returnUrl, string? error = null, int statusCode = StatusCodes.Status200OK) =>
        new(new Dictionary<string, object?>
        {
            [nameof(LoginPage.ReturnUrl)] = LocalUrl.OrHome(returnUrl),
            [nameof(LoginPage.Error)] = error,
        })
        {
            StatusCode = statusCode,
        };
}
