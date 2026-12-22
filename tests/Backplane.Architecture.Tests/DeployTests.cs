using System.Diagnostics;
using System.Text.Json;

namespace Backplane.Architecture.Tests;

/// <summary>The Compose example in deploy/ must stay valid and keep secrets and hostnames out of committed files.</summary>
public sealed class DeployTests
{
    private static string Read(string name) => File.ReadAllText(Path.Combine(Repository.Root.FullName, "deploy", name));

    [Fact]
    public void EnvExample_ListsEveryVariableThatComposeRequires()
    {
        var compose = Read("compose.yml");
        var example = Read(".env.example");

        var used = System.Text.RegularExpressions.Regex.Matches(compose, @"\$\{(BACKPLANE_[A-Z_]+)")
            .Select(m => m.Groups[1].Value)
            .Distinct();

        foreach (var variable in used)
        {
            Assert.Contains($"{variable}=", example, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Caddyfile_TakesTheDomainFromTheEnvironment()
    {
        Assert.Contains("{$BACKPLANE_DOMAIN}", Read("Caddyfile"), StringComparison.Ordinal);
    }

    [Fact]
    public void DotEnv_IsGitIgnored()
    {
        var ignore = File.ReadAllLines(Path.Combine(Repository.Root.FullName, ".gitignore"));

        Assert.Contains(".env", ignore.Select(l => l.Trim()));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Compose_IsValid_AndPublishesPortsOnlyForCaddy()
    {
        // Work on a copy so the repository is never modified.
        var directory = Directory.CreateTempSubdirectory("backplane-deploy-");
        try
        {
            var source = Path.Combine(Repository.Root.FullName, "deploy");
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(directory.FullName, Path.GetFileName(file)));
            }

            File.WriteAllText(Path.Combine(directory.FullName, "backplane.yml"), "pages: []\n");

            var start = new ProcessStartInfo("docker", ["compose", "--env-file", ".env.example", "config", "--format", "json"])
            {
                WorkingDirectory = directory.FullName,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);

            Assert.True(process.ExitCode == 0, await error);

            using var json = JsonDocument.Parse(await output);
            var published = json.RootElement.GetProperty("services").EnumerateObject()
                .Where(service => service.Value.TryGetProperty("ports", out _))
                .Select(service => service.Name);

            Assert.Equal(["caddy"], published);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
