using System;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// What differs between the two engines of the family that one describer serves: data with two instances, so that a
/// later member is a value each engine's fixture shows.  Nothing else of the describer compares a dialect or an
/// engine's name.
/// </summary>
/// <param name="Dialect">The dialect of the engine's queries.</param>
/// <param name="EngineName">The engine's name, as a message gives it.</param>
/// <param name="Floor">The oldest server of the engine that the describer supports.</param>
/// <param name="VersionMark">
/// The text that the engine's version holds and the other's does not, or null for MySQL, whose version holds none.
/// </param>
internal sealed record MySqlFlavour(SqlDialect Dialect, string EngineName, ServerFloor Floor, string? VersionMark)
{
    private const string MariaDbMark = "MariaDB";

    /// <summary>MySQL, from 8.4.</summary>
    public static MySqlFlavour MySql { get; } = new(SqlDialect.MySql, "MySQL", new ServerFloor(8, 4), null);

    /// <summary>MariaDB, from 10.11, whose version holds <c>MariaDB</c>.</summary>
    public static MySqlFlavour MariaDb { get; } =
        new(SqlDialect.MariaDb, "MariaDB", new ServerFloor(10, 11), MariaDbMark);

    /// <summary>The flavour of a dialect of the family.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The dialect is none of the family's.</exception>
    public static MySqlFlavour Of(SqlDialect dialect) =>
        dialect switch
        {
            SqlDialect.MySql => MySql,
            SqlDialect.MariaDb => MariaDb,
            SqlDialect.Ansi
            or SqlDialect.SqlServer
            or SqlDialect.PostgreSql
            or SqlDialect.Sqlite
            or SqlDialect.Oracle
            or SqlDialect.CockroachDb => throw new ArgumentOutOfRangeException(
                nameof(dialect),
                dialect,
                "The dialect is not one of MySQL's family."
            ),
            _ => throw UnexpectedEnumValueException.Of(dialect),
        };

    /// <summary>
    /// The flavour of the server that reported a version: MariaDB's when the version holds its mark, ignoring case,
    /// and MySQL's otherwise, so a fork or a proxy with another version is taken for MySQL.  MariaDB's version holds
    /// the mark both as <c>VERSION()</c> gives it and in the handshake, which starts with <c>5.5.5-</c> before 11.0.
    /// </summary>
    /// <param name="version">
    /// The version the server reported, such as <c>8.4.13</c> or <c>11.8.10-MariaDB-ubu2404</c>.
    /// </param>
    public static MySqlFlavour OfServer(string version) =>
        version.Contains(MariaDbMark, StringComparison.OrdinalIgnoreCase) ? MariaDb : MySql;
}
