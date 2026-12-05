using System;
using System.Collections.Generic;
using System.Linq;

namespace SqlSource.Repository;

// An engine that is built but not released.  The dialect is the name a `-- dialect:` marker gives, and the site folder
// the one under site/reference/databases/ that the engine's pages will have.
public sealed record DarkEngine(string Dialect, string DisplayName, string SiteFolder);

// The things the repository keeps hidden until the engines launch, as text, since this project references nothing.
// Phase 6 of the MySQL and MariaDB epic removes the list with the switch.
public static class DarkEngines
{
    public static IReadOnlyList<DarkEngine> All { get; } =
    [new("mysql", "MySQL", "mysql"), new("mariadb", "MariaDB", "mariadb")];

    // The diagnostics only a dark engine reports, by id; a unit that adds one lists it here.
    public static IReadOnlyList<string> Diagnostics { get; } = ["SQLSRC300", "SQLSRC301"];

    public static bool HoldsDialect(string dialect) =>
        All.Any(engine => string.Equals(engine.Dialect, dialect, StringComparison.Ordinal));

    public static bool HoldsDiagnostic(string id) =>
        Diagnostics.Any(held => string.Equals(held, id, StringComparison.Ordinal));

    public static bool HoldsSiteFolder(string folder) =>
        All.Any(engine => string.Equals(engine.SiteFolder, folder, StringComparison.Ordinal));
}
