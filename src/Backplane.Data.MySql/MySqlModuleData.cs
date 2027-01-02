using System.Reflection;

namespace Backplane.Data.MySql;

/// <summary>A module that stores data in MySQL: its id, its connection and the assembly that holds its migrations.</summary>
internal sealed record MySqlModuleData(string ModuleId, string ConnectionName, Assembly MigrationsAssembly);
