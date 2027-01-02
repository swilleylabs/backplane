using System.Reflection;
using Backplane.Abstractions;

namespace Backplane.Host;

internal static class ModuleAssemblies
{
    /// <summary>The registered modules' assemblies, where the router and the endpoints find module pages.</summary>
    public static Assembly[] Of(IEnumerable<IDashboardModule> modules) =>
        [.. modules.Select(m => m.GetType().Assembly).Where(a => a != typeof(ModuleAssemblies).Assembly).Distinct()];
}
