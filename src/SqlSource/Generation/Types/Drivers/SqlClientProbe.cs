using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using SqlSource.Diagnostics;

namespace SqlSource.Generation.Types.Drivers;

/// <summary>
/// What a project references of Microsoft.Data.SqlClient: whether it references the driver at all, and which of the
/// versions that the SQL Server map tells apart.  Each flag is the presence of a type that first appeared in that
/// version.  The value is equal from one edit to the next, so nothing after the probe runs again.
/// </summary>
/// <param name="Referenced">
/// Whether <c>Microsoft.Data.SqlClient.SqlConnection</c>, which every version has, is found.
/// </param>
/// <param name="AtLeast61">
/// Whether <c>Microsoft.Data.SqlTypes.SqlVector`1</c>, first in 6.1 on every target framework, is found.  A driver
/// without it is below the floor, and its column lacks the types that 6.1 brought.
/// </param>
/// <param name="AtLeast7">
/// Whether <c>Microsoft.Data.SqlClient.SspiContextProvider</c>, first in 7.0 on every target framework and in no 6.x,
/// is found.
/// </param>
/// <param name="Version">
/// The version of the newest referenced assembly named <c>Microsoft.Data.SqlClient</c>: its informational version up to
/// a <c>+</c> or a space, which is the version of its package, or, without one, the major of its identity alone, since
/// the identity of a package's assembly keeps its major and no more.  Null when there is none.  For the diagnostics
/// alone: the flags choose the column.
/// </param>
internal sealed record SqlClientProbe(bool Referenced, bool AtLeast61, bool AtLeast7, string? Version) : IDriverProbe
{
    private const string AssemblyName = "Microsoft.Data.SqlClient";

    // The newest major whose types the map knows.
    private const int NewestKnownMajor = 7;

    /// <summary>
    /// The column of the SQL Server map that the driver chooses: that of the newest version whose type the project has.
    /// </summary>
    public SqlClientColumn Column =>
        (AtLeast7, AtLeast61, Referenced) switch
        {
            (true, _, _) => SqlClientColumn.SqlClient7,
            (_, true, _) => SqlClientColumn.SqlClient61,
            (_, _, true) => SqlClientColumn.OlderThan61,
            _ => SqlClientColumn.None,
        };

    /// <summary>
    /// Whether the project references a Microsoft.Data.SqlClient older than 6.1, which is <c>SQLSRC267</c>.
    /// </summary>
    public bool IsBelowTheFloor => Referenced && !AtLeast61;

    /// <summary>
    /// Whether the project references a Microsoft.Data.SqlClient of a major newer than the map knows, which is
    /// <c>SQLSRC268</c>.
    /// </summary>
    public bool IsNewerThanKnown => Referenced && Versions.LeadingMajor(Version) > NewestKnownMajor;

    /// <inheritdoc />
    public IEnumerable<DriverFinding> Findings
    {
        get
        {
            if (IsBelowTheFloor)
            {
                yield return new DriverFinding(SqlDiagnostics.SqlClientTooOld, VersionText);
            }

            if (IsNewerThanKnown)
            {
                yield return new DriverFinding(SqlDiagnostics.SqlClientNewerThanKnown, VersionText);
            }
        }
    }

    /// <summary>The version as a diagnostic names it.</summary>
    public string VersionText => Version ?? DriverProbes.UnknownVersion;

    /// <summary>
    /// Reads the probe from <paramref name="compilation" />: three type lookups, and the assembly of the driver's
    /// connection type for its version.  Of two such assemblies named <c>Microsoft.Data.SqlClient</c>, the newer gives
    /// the version.  Never throws.
    /// </summary>
    public static SqlClientProbe Read(Compilation compilation)
    {
        var connections = compilation.GetTypesByMetadataName("Microsoft.Data.SqlClient.SqlConnection");
        return new(
            !connections.IsEmpty,
            DriverProbes.Has(compilation, "Microsoft.Data.SqlTypes.SqlVector`1"),
            DriverProbes.Has(compilation, "Microsoft.Data.SqlClient.SspiContextProvider"),
            connections.IsEmpty ? null : ReadVersion(connections)
        );
    }

    // The newest assembly named Microsoft.Data.SqlClient that defines the connection type, whose informational
    // version gives the package's, or without one the identity's major.
    private static string? ReadVersion(ImmutableArray<INamedTypeSymbol> connections) =>
        DriverProbes.NewestNamed(connections, AssemblyName) is { } newest
            ? DriverProbes.PackageVersionOf(newest)
                ?? newest.Identity.Version.Major.ToString(CultureInfo.InvariantCulture)
            : null;
}
