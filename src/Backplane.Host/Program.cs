using System.Reflection;
using Backplane.Host;
using Backplane.Modules.Bookmarks;
using Backplane.Modules.MarketCycles;
using Backplane.Modules.Rss;
using Backplane.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddBackplane(backplane =>
{
    backplane.AddModule<BookmarksModule>();
    backplane.AddModule<RssModule>();
    backplane.AddModule<MarketCyclesModule>();
});

var app = builder.Build();

// First, so everything after it (HSTS, redirects, generated links) sees the proxy's scheme and client address.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// Behind a proxy the app listens on HTTP only. Redirecting then would warn about a missing HTTPS port,
// so redirect only when the app knows one. The proxy's X-Forwarded-Proto already marks requests as https.
if (HttpsPort.IsKnown(app.Configuration))
{
    app.UseHttpsRedirection();
}

// Authentication and authorization see the forwarded scheme. Antiforgery comes after both, so it knows the user.
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapBackplane();
app.MapDefaultEndpoints();
app.MapGet("/version", () =>
{
    var informationalVersion = typeof(Program).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
    var version = VersionFormatter.StripBuildMetadata(informationalVersion);

    return Results.Ok(new { version });
});

await app.RunAsync();
