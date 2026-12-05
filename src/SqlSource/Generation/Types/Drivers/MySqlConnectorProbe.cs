using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace SqlSource.Generation.Types.Drivers;

/// <summary>
/// What a project references of MySqlConnector, the driver of MySQL and MariaDB: whether it references the driver at
/// all.  The value is equal from one edit to the next, so nothing after the probe runs again.  It reads no version, so
/// it finds no driver below a floor and reports nothing.
/// </summary>
/// <param name="Referenced">Whether <c>MySqlConnector.MySqlConnection</c>, which every version has, is found.</param>
internal sealed record MySqlConnectorProbe(bool Referenced) : IDriverProbe
{
    /// <inheritdoc />
    public bool IsBelowTheFloor => false;

    /// <inheritdoc />
    public IEnumerable<DriverFinding> Findings => [];

    /// <summary>Reads the probe from <paramref name="compilation" />: one type lookup.  Never throws.</summary>
    public static MySqlConnectorProbe Read(Compilation compilation) =>
        new(DriverProbes.Has(compilation, "MySqlConnector.MySqlConnection"));
}
