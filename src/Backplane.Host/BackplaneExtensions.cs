using Backplane.Abstractions;
using Backplane.Host.Authentication;
using Backplane.Host.Components;
using Backplane.Host.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using IPNetwork = System.Net.IPNetwork;

namespace Backplane.Host;

public static class BackplaneExtensions
{
    /// <summary>Adds Backplane: the registered modules, the widget catalog and the dashboard from the YAML file.</summary>
    public static WebApplicationBuilder AddBackplane(this WebApplicationBuilder builder, Action<BackplaneBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();
        builder.Services.AddOptions<BackplaneOptions>()
            .BindConfiguration("Backplane")
            .ValidateDataAnnotations()
            .ValidateOnStart();

        builder.Services.AddSingleton<IValidateOptions<BackplaneOptions>, BackplaneOptionsValidator>();
        builder.AddBackplaneAuthentication();

        builder.Services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<BackplaneOptions>>((options, backplane) => ConfigureForwardedHeaders(options, backplane.Value.ForwardedHeaders));
        builder.Services.AddDataProtection();
        builder.Services.AddOptions<DataProtectionOptions>()
            .Configure<IOptions<BackplaneOptions>>((options, backplane) => options.ApplicationDiscriminator = backplane.Value.DataProtection.ApplicationName);
        builder.Services.AddOptions<KeyManagementOptions>()
            .Configure<IOptions<BackplaneOptions>, ILoggerFactory>((options, backplane, loggerFactory) =>
            {
                if (!string.IsNullOrWhiteSpace(backplane.Value.DataProtection.KeyDirectory))
                {
                    options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(backplane.Value.DataProtection.KeyDirectory), loggerFactory);
                }
            });

        configure(new BackplaneBuilder(builder.Services, builder.Configuration));

        builder.Services.AddSingleton(sp => WidgetCatalog.Create(sp.GetServices<IDashboardModule>()));
        builder.Services.AddSingleton(sp => DashboardLoader.Load(
            Path.Combine(sp.GetRequiredService<IHostEnvironment>().ContentRootPath, sp.GetRequiredService<IOptions<BackplaneOptions>>().Value.DashboardFile),
            sp.GetRequiredService<WidgetCatalog>()));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<WidgetRefreshService>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<WidgetRefreshService>());
        builder.Services.AddHostedService<BackplaneStartupCheck>();

        return builder;
    }

    /// <summary>Maps Backplane's static assets and pages.</summary>
    public static WebApplication MapBackplane(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // The sign-in page needs this one stylesheet. Every other asset, including modules' own, requires sign-in.
        app.MapStaticAssets().Add(endpoint =>
        {
            if (endpoint is RouteEndpointBuilder { RoutePattern.RawText: "app.css" })
            {
                endpoint.Metadata.Add(new AllowAnonymousAttribute());
            }
        });
        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();
        app.MapAccountEndpoints();

        return app;
    }

    private static void ConfigureForwardedHeaders(ForwardedHeadersOptions options, ForwardedHeadersSettings settings)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        // The defaults trust loopback only. Anything else, such as the container network, comes from configuration.
        foreach (var proxy in settings.KnownProxies)
        {
            options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
        }

        foreach (var network in settings.KnownNetworks)
        {
            options.KnownIPNetworks.Add(IPNetwork.Parse(network));
        }
    }
}
