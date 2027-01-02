namespace Backplane.Architecture.Tests;

/// <summary>The dependency rules from docs/standards/architecture.md.</summary>
public sealed class DependencyRulesTests
{
    private const string Abstractions = "Backplane.Abstractions";
    private const string MySqlData = "Backplane.Data.MySql";

    [Fact]
    public void Abstractions_ReferencesNoOtherProject()
    {
        var project = Repository.SourceProjects.Single(p => Repository.NameOf(p) == Abstractions);

        Assert.Empty(Repository.ProjectReferencesOf(project));
    }

    [Fact]
    public void MySqlData_ReferencesNoHostOrModule()
    {
        var project = Repository.SourceProjects.Single(p => Repository.NameOf(p) == MySqlData);

        Assert.DoesNotContain(Repository.ProjectReferencesOf(project), reference => reference != Abstractions);
    }

    [Fact]
    public void Modules_ReferenceOnlyAbstractionsAndTheDataPackage()
    {
        var violations = Repository.ModuleProjects
            .SelectMany(module => Repository.ProjectReferencesOf(module)
                .Where(reference => reference is not (Abstractions or MySqlData))
                .Select(reference => $"{Repository.NameOf(module)} -> {reference}"))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void Modules_AreNamedAfterTheirFolder()
    {
        var misnamed = Repository.ModuleProjects
            .Where(p => !Repository.NameOf(p).StartsWith("Backplane.Modules.", StringComparison.Ordinal))
            .Select(Repository.NameOf)
            .ToArray();

        Assert.Empty(misnamed);
    }

    [Fact]
    public void OnlyTheHostAndTests_ReferenceModules()
    {
        var violations = Repository.SourceProjects
            .Where(p => Repository.NameOf(p) != "Backplane.Host")
            .SelectMany(project => Repository.ProjectReferencesOf(project)
                .Where(reference => reference.StartsWith("Backplane.Modules.", StringComparison.Ordinal))
                .Select(reference => $"{Repository.NameOf(project)} -> {reference}"))
            .ToArray();

        Assert.Empty(violations);
    }

    [Theory]
    [InlineData("ElementSql")]
    [InlineData("MySqlConnector")]
    public void Abstractions_DoesNotReferenceDataPackages(string package)
    {
        var project = Repository.SourceProjects.Single(p => Repository.NameOf(p) == Abstractions);

        var violations = Repository.PackageReferencesOf(project)
            .Where(name => name.StartsWith(package, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void Host_HasNothingKeycloakSpecific()
    {
        var host = Repository.SourceProjects.Single(p => Repository.NameOf(p) == "Backplane.Host");
        var packages = Repository.PackageReferencesOf(host)
            .Where(name => name.Contains("Keycloak", StringComparison.OrdinalIgnoreCase));
        var sources = host.Directory!.EnumerateFiles("*.*", SearchOption.AllDirectories)
            .Where(f => f.Extension is ".cs" or ".razor" or ".json" or ".csproj" or ".yml")
            .Where(f => !f.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f.FullName).Contains("keycloak", StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Name);

        Assert.Empty(packages);
        Assert.Empty(sources);
    }

    [Fact]
    public void DevRealm_HasTheBackplaneClientAndOneUser()
    {
        var path = Path.Combine(Repository.Root.FullName, "src", "Backplane.AppHost", "realms", "backplane-realm.json");
        using var realm = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));

        var clients = realm.RootElement.GetProperty("clients").EnumerateArray().Select(c => c.GetProperty("clientId").GetString());
        Assert.Equal(["backplane"], clients);
        Assert.Equal(1, realm.RootElement.GetProperty("users").GetArrayLength());
        Assert.Equal("${BACKPLANE_CLIENT_SECRET}", realm.RootElement.GetProperty("clients")[0].GetProperty("secret").GetString());
    }
}
