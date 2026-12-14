using System;
using System.Collections.Generic;
using System.Linq;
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
/// <param name="ServerErrors">
/// The error numbers that this engine alone gives and that <see cref="ConnectionErrors" /> does not read for both: each
/// with its text and its help.  A number of the other engine's rows is read as any other, by the server's message.
/// </param>
internal sealed record MySqlFlavour(
    SqlDialect Dialect,
    string EngineName,
    ServerFloor Floor,
    string? VersionMark,
    IReadOnlyList<MySqlServerErrorRow> ServerErrors
)
{
    private const string MariaDbMark = "MariaDB";

    // MySQL's numbers whose message names an account, a user or a host, on every image the findings measured.
    private static readonly int[] MySqlAccountNumbers =
    [
        3118,
        3162,
        3163,
        3211,
        3212,
        3232,
        3523,
        3524,
        3530,
        3531,
        3628,
        3638,
        3639,
        3878,
        3879,
        3880,
        3894,
        3895,
        3897,
        3914,
        3925,
        3926,
        3928,
        3946,
        3955,
        4005,
        4006,
        4027,
        4060,
        4064,
        4102,
        6126,
        6127,
    ];

    // MariaDB's.
    private static readonly int[] MariaDbAccountNumbers = [1275, 1700, 1959, 1961, 1962, 1973, 1974, 4227];

    /// <summary>MySQL, from 8.4.</summary>
    public static MySqlFlavour MySql { get; } =
        new(
            SqlDialect.MySql,
            "MySQL",
            new ServerFloor(8, 4),
            null,
            [
                new MySqlServerErrorRow(
                    3024,
                    ConnectionTexts.NoAnswerInTime,
                    "the server's max_execution_time stopped a query of the describer's own: raise it, or set it to 0, "
                        + "which sets no limit, and describe again"
                ),
                .. MySqlAccountNumbers.Select(static number => new MySqlServerErrorRow(
                    number,
                    ConnectionErrors.AccountNamed,
                    null
                )),
            ]
        );

    /// <summary>MariaDB, from 10.11, whose version holds <c>MariaDB</c>.</summary>
    public static MySqlFlavour MariaDb { get; } =
        new(
            SqlDialect.MariaDb,
            "MariaDB",
            new ServerFloor(10, 11),
            MariaDbMark,
            [
                new MySqlServerErrorRow(
                    1969,
                    ConnectionTexts.NoAnswerInTime,
                    "the server's max_statement_time stopped a query of the describer's own: raise it, or set it to 0, "
                        + "which sets no limit, and describe again"
                ),
                new MySqlServerErrorRow(1446, ConnectionErrors.DefinerRefused, null),
                .. MariaDbAccountNumbers.Select(static number => new MySqlServerErrorRow(
                    number,
                    ConnectionErrors.AccountNamed,
                    null
                )),
            ]
        );

    /// <summary>The row of an error number that this engine alone gives, or null for any other number.</summary>
    /// <param name="number">The error's number.</param>
    public MySqlServerErrorRow? ServerErrorOf(int number) => ServerErrors.FirstOrDefault(row => row.Number == number);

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
