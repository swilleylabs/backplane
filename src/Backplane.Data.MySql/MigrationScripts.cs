using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using DbUp.Engine;
using DbUp.Support;

namespace Backplane.Data.MySql;

/// <summary>Finds a module's embedded <c>Migrations/V{n}__Description.sql</c> scripts and orders them by n.</summary>
internal static partial class MigrationScripts
{
    public static IReadOnlyList<SqlScript> Find(Assembly assembly)
    {
        var prefix = assembly.GetName().Name + ".Migrations.";
        var scripts = new SortedDictionary<int, SqlScript>();
        foreach (var resource in assembly.GetManifestResourceNames().Where(r => r.StartsWith(prefix, StringComparison.Ordinal)))
        {
            var fileName = resource[prefix.Length..];
            var match = FileName().Match(fileName);
            if (!match.Success)
            {
                throw new InvalidOperationException($"Migration '{fileName}' in {assembly.GetName().Name} must be named V{{n}}__Description.sql.");
            }

            var version = int.Parse(match.Groups["version"].Value, CultureInfo.InvariantCulture);
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!); // The name came from this assembly.
            var script = new SqlScript(fileName, reader.ReadToEnd(), new SqlScriptOptions { ScriptType = ScriptType.RunOnce, RunGroupOrder = version });
            if (!scripts.TryAdd(version, script))
            {
                throw new InvalidOperationException($"Migrations '{scripts[version].Name}' and '{fileName}' in {assembly.GetName().Name} share version {version}.");
            }
        }

        return scripts.Count > 0
            ? [.. scripts.Values]
            : throw new InvalidOperationException($"{assembly.GetName().Name} has no migrations. Embed Migrations/V{{n}}__*.sql files as resources.");
    }

    [GeneratedRegex(@"^V(?<version>[1-9][0-9]{0,8})__\w+\.sql$", RegexOptions.CultureInvariant)]
    private static partial Regex FileName();
}
