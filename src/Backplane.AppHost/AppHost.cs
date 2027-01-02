// Local development orchestration.
var builder = DistributedApplication.CreateBuilder(args);

// The dev client secret is generated per machine and kept by Aspire. It is never committed.
var clientSecret = builder.AddParameter(
    "oidc-client-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true);

// No data volume: Keycloak imports a realm only when it doesn't exist yet, so a fresh start each run
// keeps realms/backplane-realm.json the source of truth. Local development only.
var keycloak = builder.AddKeycloak("keycloak")
    .WithRealmImport("./realms")
    .WithEnvironment("BACKPLANE_CLIENT_SECRET", clientSecret);

var host = builder.AddDotnetProject("host", "../Backplane.Host/Backplane.Host.csproj")
    .WithEnvironment("Backplane__Authentication__Oidc__Authority",
        ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/backplane"))
    .WithEnvironment("Backplane__Authentication__Oidc__ClientId", "backplane")
    .WithEnvironment("Backplane__Authentication__Oidc__ClientSecret", clientSecret)
    .WaitFor(keycloak);

// The market cycles module needs a free FRED key, so it and its database run only once you have set one:
// dotnet user-secrets set Parameters:fred-api-key <key> --project src/Backplane.AppHost
if (!string.IsNullOrWhiteSpace(builder.Configuration["Parameters:fred-api-key"]))
{
    // A volume, because the history is the point of the module.
    var database = builder.AddMySql("mysql").WithImageTag("8.4").WithDataVolume("backplane-mysql").AddDatabase("backplane");
    host.WithReference(database)
        .WaitFor(database)
        .WithEnvironment("Modules__MarketCycles__Enabled", "true")
        .WithEnvironment("Modules__MarketCycles__FredApiKey", builder.AddParameter("fred-api-key", secret: true));
}

await builder.Build().RunAsync();
