using Backplane.Abstractions;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backplane.Host.Tests.Support;

public sealed class TestModule : IDashboardModule
{
    public string Id => "test";

    public string DisplayName => "Test";

    public IReadOnlyList<NavItem> Navigation => [new NavItem("Test tools", "/test/tools")];

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }
}

public sealed record EchoSettings
{
    [System.ComponentModel.DataAnnotations.Required]
    public string? Text { get; init; }
}

public sealed record NoSettings;

[Widget("test.echo")]
public sealed class EchoWidget : DashboardWidget<EchoSettings>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "p");
        builder.AddAttribute(1, "class", "echo");
        builder.AddContent(2, Settings.Text);
        builder.CloseElement();
    }
}

[Widget("test.throwing")]
public sealed class ThrowingWidget : DashboardWidget<NoSettings>
{
    protected override void BuildRenderTree(RenderTreeBuilder builder) =>
        throw new InvalidOperationException("boom");
}

[Microsoft.AspNetCore.Components.Route("/test/tools")]
public sealed class ToolsPage : Microsoft.AspNetCore.Components.ComponentBase
{
    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddMarkupContent(0, "<h1>Tools from a module</h1>");
}
