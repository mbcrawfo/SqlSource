using System.Collections.Immutable;
using System.Linq;
using SqlSource.Settings;

namespace SqlSource.Parsing;

/// <summary>
/// The dialects whose database can be asked to describe a query.  An output of <c>Models</c> or <c>Methods</c> needs
/// one of them.  The <c>sqlsource</c> tool reads this list, and so does the generator.
/// </summary>
internal static class SqlDescribableDialects
{
    // Both answers of All, built once: a call allocates nothing.  The released one leaves out the engines that
    // UnreleasedEngines.Holds holds.
    private static readonly ImmutableArray<SqlDialect> WithUnreleased = ImmutableArray.CreateRange(
        DatabaseEngines.All,
        DialectOf
    );

    private static readonly ImmutableArray<SqlDialect> Released = ImmutableArray.CreateRange(
        DatabaseEngines.All.Where(engine => !UnreleasedEngines.Holds(engine)).ToImmutableArray(),
        DialectOf
    );

    /// <summary>
    /// The dialects that count, one for each member of <see cref="DatabaseEngine" /> that does, by
    /// <see cref="DialectOf" /> in the enum's order, which is the order a message names them: every engine's when the
    /// switch is on, and those <see cref="UnreleasedEngines.Holds" /> does not hold when it is off.
    /// </summary>
    public static ImmutableArray<SqlDialect> All(UnreleasedEngines unreleased) =>
        unreleased.On ? WithUnreleased : Released;

    // Removed by a later task of this unit, once its callers pass the switch.
    public static bool Contains(SqlDialect dialect) => Contains(dialect, UnreleasedEngines.Off);

    /// <summary>Whether <see cref="All(UnreleasedEngines)" /> holds the dialect.</summary>
    public static bool Contains(SqlDialect dialect, UnreleasedEngines unreleased) => All(unreleased).Contains(dialect);

    /// <summary>
    /// The engine of the dialect, for code that is past a gate and so knows the dialect counts: the inverse of
    /// <see cref="DialectOf" />, and null for a dialect with no engine, which is every dialect but
    /// <see cref="SqlDialect.PostgreSql" /> and <see cref="SqlDialect.SqlServer" />.  The one switch over
    /// <see cref="SqlDialect" />, which the other members derive from.
    /// </summary>
    public static DatabaseEngine? OwnEngineOf(SqlDialect dialect) =>
        dialect switch
        {
            SqlDialect.PostgreSql => DatabaseEngine.PostgreSql,
            SqlDialect.SqlServer => DatabaseEngine.SqlServer,
            SqlDialect.Ansi
            or SqlDialect.MySql
            or SqlDialect.MariaDb
            or SqlDialect.Sqlite
            or SqlDialect.Oracle
            or SqlDialect.CockroachDb => null,
            _ => throw UnexpectedEnumValueException.Of(dialect),
        };

    /// <summary>
    /// The engine of the dialect when <see cref="Contains(SqlDialect, UnreleasedEngines)" />, and null when the
    /// dialect cannot be described.
    /// </summary>
    public static DatabaseEngine? DescribingEngineOf(SqlDialect dialect, UnreleasedEngines unreleased) =>
        Contains(dialect, unreleased) ? OwnEngineOf(dialect) : null;

    /// <summary>
    /// The switch as a file of the dialect that passed a gate saw it: on when the dialect's own engine is one
    /// <see cref="UnreleasedEngines.Holds" /> holds.
    /// </summary>
    public static UnreleasedEngines GateOf(SqlDialect dialect) =>
        new(OwnEngineOf(dialect) is { } engine && UnreleasedEngines.Holds(engine));

    /// <summary>
    /// The describable dialect of the engine, the inverse of <see cref="OwnEngineOf" />.
    /// </summary>
    public static SqlDialect DialectOf(DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => SqlDialect.PostgreSql,
            DatabaseEngine.SqlServer => SqlDialect.SqlServer,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    /// <summary>
    /// The engine whose rules read a file's type override: the dialect's own engine when
    /// <see cref="Contains(SqlDialect, UnreleasedEngines)" />, and PostgreSQL for every other dialect, which only a
    /// marker's type override reads, by PostgreSQL's rules.
    /// </summary>
    public static DatabaseEngine EngineOf(SqlDialect dialect, UnreleasedEngines unreleased) =>
        DescribingEngineOf(dialect, unreleased) ?? DatabaseEngine.PostgreSql;

    // Removed by a later task of this unit, once its callers pass the switch.
    public static DatabaseEngine EngineOf(SqlDialect dialect) => EngineOf(dialect, UnreleasedEngines.Off);
}
