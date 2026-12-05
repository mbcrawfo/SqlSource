using System;
using SqlSource.Generation.Methods;
using SqlSource.Settings;

namespace SqlSource.Generation.Converters;

/// <summary>
/// The engines and drivers that a library's converter serves, as flags.  PostgreSQL is two, since Npgsql 10 reads and
/// writes some types that Npgsql 9 and before do not.
/// </summary>
[Flags]
internal enum ConverterTargets
{
    /// <summary>No engine or driver.</summary>
    None = 0,

    /// <summary>SQL Server.</summary>
    SqlServer = 1,

    /// <summary>PostgreSQL through a version of Npgsql before 10.</summary>
    NpgsqlBefore10 = 2,

    /// <summary>PostgreSQL through Npgsql 10 or later.</summary>
    Npgsql10 = 4,

    /// <summary>MySQL and MariaDB, through MySqlConnector, which serves both.</summary>
    MySqlConnector = 8,
}

/// <summary>The target of a query's engine and driver.</summary>
internal static class ConverterTargetsExtensions
{
    /// <summary>
    /// Every target of every engine, the union of <see cref="AllOf" /> over <see cref="DatabaseEngines.All" />.
    /// </summary>
    public static ConverterTargets All { get; } = UnionOfEngines();

    /// <summary>
    /// One more than the highest <see cref="SlotOf" />: the length of an array with a place for each target.
    /// </summary>
    public static int SlotCount { get; } = HighestBitOf(All) + 1;

    /// <summary>Every target of <paramref name="engine" />: for PostgreSQL both of Npgsql's.</summary>
    public static ConverterTargets AllOf(DatabaseEngine engine) =>
        // IDE0072 holds this switch whole: it fails the build for an engine that has no arm.
        engine switch
        {
            DatabaseEngine.PostgreSql => ConverterTargets.NpgsqlBefore10 | ConverterTargets.Npgsql10,
            DatabaseEngine.SqlServer => ConverterTargets.SqlServer,
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => ConverterTargets.MySqlConnector,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    /// <summary>
    /// The number of the bit of <paramref name="target" />, from 0, for a value that is exactly one bit of
    /// <see cref="All" />.  Throws <see cref="UnexpectedEnumValueException" /> for any other, none included.
    /// </summary>
    public static int SlotOf(ConverterTargets target)
    {
        var bits = (int)target;
        if (bits == 0 || (bits & (bits - 1)) != 0 || (target & All) != target)
        {
            throw UnexpectedEnumValueException.Of(target);
        }

        return HighestBitOf(target);
    }

    /// <summary>
    /// The one target that a query of <paramref name="engine" /> is on: <see cref="ConverterTargets.SqlServer" />,
    /// <see cref="ConverterTargets.MySqlConnector" /> for MySQL and MariaDB, or for PostgreSQL
    /// <see cref="ConverterTargets.Npgsql10" /> when <paramref name="drivers" /> say the project references Npgsql 10
    /// or later, else <see cref="ConverterTargets.NpgsqlBefore10" />.
    /// </summary>
    public static ConverterTargets Of(DatabaseEngine engine, MethodDrivers drivers) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => drivers.PostgresAtLeast10
                ? ConverterTargets.Npgsql10
                : ConverterTargets.NpgsqlBefore10,
            DatabaseEngine.SqlServer => ConverterTargets.SqlServer,
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => ConverterTargets.MySqlConnector,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    private static ConverterTargets UnionOfEngines()
    {
        var all = ConverterTargets.None;
        foreach (var engine in DatabaseEngines.All)
        {
            all |= AllOf(engine);
        }

        return all;
    }

    private static int HighestBitOf(ConverterTargets target)
    {
        var bits = (int)target;
        var highest = -1;
        while (bits != 0)
        {
            highest++;
            bits >>= 1;
        }

        return highest;
    }
}
