using System.Collections.Generic;

namespace SqlSource.Generation.Types.Drivers;

/// <summary>
/// The probe of a driver that no probe reads yet: never referenced, so its engine's queries never have a method, and
/// it finds nothing.  <see cref="DriverProbes.Of" /> gives it for MySQL and MariaDB until unit 1-2 reads
/// MySqlConnector.
/// </summary>
internal sealed class UnreferencedDriverProbe : IDriverProbe
{
    private UnreferencedDriverProbe() { }

    /// <summary>The one probe.</summary>
    public static UnreferencedDriverProbe Instance { get; } = new();

    /// <inheritdoc />
    public bool Referenced => false;

    /// <inheritdoc />
    public bool IsBelowTheFloor => false;

    /// <inheritdoc />
    public IEnumerable<DriverFinding> Findings => [];
}
