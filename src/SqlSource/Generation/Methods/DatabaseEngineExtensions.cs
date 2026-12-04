using SqlSource.Parsing;
using SqlSource.Settings;

namespace SqlSource.Generation.Methods;

internal static class DatabaseEngineExtensions
{
    /// <summary>The flag of the engine's queries in <see cref="MethodEngines" />.</summary>
    public static MethodEngines ToMethodEngines(this DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => MethodEngines.Postgres,
            DatabaseEngine.SqlServer => MethodEngines.SqlServer,
            DatabaseEngine.MySql => MethodEngines.MySql,
            DatabaseEngine.MariaDb => MethodEngines.MariaDb,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    /// <summary>
    /// The database's name as a diagnostic gives it: <c>PostgreSQL</c>, <c>SQL Server</c>, <c>MySQL</c> or
    /// <c>MariaDB</c>.
    /// </summary>
    public static string DatabaseName(this DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => "PostgreSQL",
            DatabaseEngine.SqlServer => "SQL Server",
            DatabaseEngine.MySql => "MySQL",
            DatabaseEngine.MariaDb => "MariaDB",
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    /// <summary>
    /// The package of the engine's driver as a diagnostic names it: <c>Npgsql</c>, <c>Microsoft.Data.SqlClient</c>, or
    /// <c>MySqlConnector</c> for MySQL and MariaDB.
    /// </summary>
    public static string DriverName(this DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => "Npgsql",
            DatabaseEngine.SqlServer => "Microsoft.Data.SqlClient",
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => "MySqlConnector",
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    /// <summary>
    /// The engine's driver's connection, from <c>global::</c>, which a repository's method makes from a connection
    /// string.
    /// </summary>
    public static string ConnectionTypeText(this DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => "global::Npgsql.NpgsqlConnection",
            DatabaseEngine.SqlServer => "global::Microsoft.Data.SqlClient.SqlConnection",
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => "global::MySqlConnector.MySqlConnection",
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    /// <summary>
    /// Whether a collection method of the engine refuses a transaction at the level, which <c>SQLSRC297</c> reports:
    /// PostgreSQL runs read uncommitted as read committed, and has no snapshot.
    /// </summary>
    public static bool RefusesIsolation(this DatabaseEngine engine, TransactionMode mode) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => mode is TransactionMode.ReadUncommitted or TransactionMode.Snapshot,
            DatabaseEngine.SqlServer => false,
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => throw UnreleasedEngines.FilledBy("3-3"),
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    /// <summary>
    /// The namespace that holds the types of the engine's driver, by which the resolver knows a connection member of
    /// the engine's driver.  Null is an engine whose driver's types the resolver does not know yet.  It is not
    /// <see cref="DriverName" />, which names the package: the two are the same for these drivers alone.
    /// </summary>
    public static string? DriverNamespace(this DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => "Npgsql",
            DatabaseEngine.SqlServer => "Microsoft.Data.SqlClient",
            // Null until unit 3-5, so that a MySqlConnector. type stays no driver's, as it is without the engines.
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => null,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };
}
