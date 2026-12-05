using SqlSource.Settings;

namespace SqlSource.Generation.Types.Drivers;

/// <summary>
/// The probe of each driver the project can reference, one for each driver, read together by the steps that need
/// more than one.  Each probe's own members are read by its type; <see cref="Of" /> gives the members that every
/// probe has for an engine.
/// </summary>
/// <param name="Npgsql">The probe of Npgsql, the driver of PostgreSQL.</param>
/// <param name="SqlClient">The probe of Microsoft.Data.SqlClient, the driver of SQL Server.</param>
/// <param name="MySqlConnector">The probe of MySqlConnector, the driver of MySQL and MariaDB.</param>
internal sealed record ReferencedDrivers(
    NpgsqlProbe Npgsql,
    SqlClientProbe SqlClient,
    MySqlConnectorProbe MySqlConnector
)
{
    /// <summary>The probe of the driver of <paramref name="engine" />.</summary>
    public IDriverProbe Of(DatabaseEngine engine) =>
        // IDE0072 holds this switch whole: it fails the build for an engine that has no arm.
        engine switch
        {
            DatabaseEngine.PostgreSql => Npgsql,
            DatabaseEngine.SqlServer => SqlClient,
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => MySqlConnector,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };
}
