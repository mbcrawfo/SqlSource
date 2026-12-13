using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// What the server says to the describe of a text it refuses, on both engines: each number and SQLSTATE the map reads
// with the help that mends it, then the errors of an account that lacks a privilege and of a view whose definer is
// gone, whose messages name the account with its host.  Those two are held to the fixed text of their number, and
// neither the failure, nor the run's log, nor a capture of the describe holds the account's name or the "@" of its
// host.
[Collection(UsesFamily.Name)]
public sealed class ErrorTests(FamilyDatabases server)
{
    private const string Query = "Refused";

    private const string GrantHelp =
        "grant the account of the connection string what the query reads, or describe with an account that has it";

    // The state of every error that a describe of a text gives with a text of its own number.
    private const string Denied = "42000";

    // The password of every account the tests make.
    private const string Password = "sqlsrc_pw_test";

    public static TheoryData<string, int, string, string?> Refusals =>
        new()
        {
            { "SELECT FROM", 1064, "42000", null },
            { "SELECT no_such_column FROM accounts", 1054, "42S22", null },
            { "SELECT id FROM no_such_table", 1146, "42S02", NoSuchTableHelp },
            { "SELECT id FROM accounts, integer_values", 1052, "23000", "name the column with its table or its alias" },
        };

    private static string NoSuchTableHelp =>
        "a table is looked up in the connection's database: name a table of another database with its database, "
        + "db.table";

    // The number and SQLSTATE are the server's, on the server's own message, with the help of the number.
    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task DescribeAsync_TextTheServerRefuses_GivesItsNumberItsStateAndTheHelpOfTheNumber(
        string sql,
        int number,
        string state,
        string? help
    )
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var described = await session.DescribeAsync(Request(sql), TestContext.Current.CancellationToken);

        var failure = ShouldBeRejected(described);
        var line = failure.ServerLines.ShouldHaveSingleItem();
        line.ShouldStartWith($"Error {number} ({state}): ");
        failure.Help.ShouldBe(help);
    }

    // An account with SELECT on one table and on one column of another, and the function the test makes: a table, a
    // column and a routine it lacks a privilege on are refused with the text of their number and the help that grants
    // it, each as the server's own message, which names the account and its host, is not.
    [Fact]
    public async Task DescribeAsync_AccountWithoutThePrivilege_GivesTheFixedTextOfTheNumber()
    {
        var user = NewName("sqlsrc_acc");
        var function = NewName("sqlsrc_fn");
        await CreateAccountAsync(user);
        try
        {
            await server.ExecuteAsync($"GRANT SELECT ON {FamilyDatabases.Database}.accounts TO '{user}'@'%'");
            await server.ExecuteAsync(
                $"GRANT SELECT (id) ON {FamilyDatabases.Database}.integer_values TO '{user}'@'%'"
            );
            await server.ExecuteAsync(
                $"CREATE FUNCTION {FamilyDatabases.Database}.{function}() RETURNS INT DETERMINISTIC RETURN 1"
            );
            try
            {
                var connection = ConnectionOf(user);
                var table = await DescribeNamingNothingAsync(connection, "SELECT id FROM victim", user);
                var column = await DescribeNamingNothingAsync(
                    connection,
                    "SELECT tinyint_value FROM integer_values",
                    user
                );
                var routine = await DescribeNamingNothingAsync(connection, $"SELECT {function}() AS one", user);

                table.ServerLines.ShouldBe([$"Error 1142 ({Denied}): {ConnectionErrors.TableDenied}"]);
                column.ServerLines.ShouldBe([$"Error 1143 ({Denied}): {ConnectionErrors.ColumnDenied}"]);
                routine.ServerLines.ShouldBe([$"Error 1370 ({Denied}): {ConnectionErrors.RoutineDenied}"]);
                foreach (var failure in new[] { table, column, routine })
                {
                    failure.Descriptor.Id.ShouldBe("SQLSRC225");
                    failure.Step.ShouldBe(DescribeStep.DescribeColumns);
                    failure.Help.ShouldBe(GrantHelp);
                }
            }
            finally
            {
                await server.ExecuteAsync($"DROP FUNCTION IF EXISTS {FamilyDatabases.Database}.{function}");
            }
        }
        finally
        {
            await server.ExecuteAsync($"DROP USER IF EXISTS '{user}'@'%'");
        }
    }

    // A SQL SECURITY DEFINER view whose definer the test drops: an account that may set the definer is refused with
    // the engine's definer error, which the image's server decides, and an account with SELECT on the view alone with
    // 1045, the server's refusal of an object, which is neither mended by a grant nor a missing definer.
    [Fact]
    public async Task DescribeAsync_ViewWhoseDefinerIsGone_GivesTheDefinerErrorAndTheObjectRefusal()
    {
        var definer = NewName("sqlsrc_def");
        var reader = NewName("sqlsrc_rd");
        var view = NewName("sqlsrc_vw");
        await server.ExecuteAsync($"CREATE USER '{definer}'@'%'");
        try
        {
            await CreateAccountAsync(reader);
            await server.ExecuteAsync(
                $"CREATE DEFINER = '{definer}'@'%' SQL SECURITY DEFINER VIEW {FamilyDatabases.Database}.{view} AS "
                    + $"SELECT id FROM {FamilyDatabases.Database}.accounts"
            );
            await server.ExecuteAsync($"GRANT SELECT ON {FamilyDatabases.Database}.{view} TO '{reader}'@'%'");
            await server.ExecuteAsync($"DROP USER '{definer}'@'%'");

            var sql = $"SELECT id FROM {view}";
            var gone = await DescribeNamingNothingAsync(server.ConnectionString, sql, definer, reader);
            var refused = await DescribeNamingNothingAsync(ConnectionOf(reader), sql, definer, reader);

            var (number, text) = FamilyDatabases.DefinerGoneOf(server.Major);
            gone.ServerLines.ShouldBe([$"Error {number} (HY000): {text}"]);
            refused.ServerLines.ShouldBe([$"Error 1045 (28000): {ConnectionErrors.ObjectRefused}"]);
            foreach (var failure in new[] { gone, refused })
            {
                failure.Descriptor.Id.ShouldBe("SQLSRC225");
                failure.Step.ShouldBe(DescribeStep.DescribeColumns);
                failure.Help.ShouldBeNull();
            }
        }
        finally
        {
            await server.ExecuteAsync($"DROP VIEW IF EXISTS {FamilyDatabases.Database}.{view}");
            await server.ExecuteAsync($"DROP USER IF EXISTS '{definer}'@'%'");
            await server.ExecuteAsync($"DROP USER IF EXISTS '{reader}'@'%'");
        }
    }

    // The describe of the text through a session of the account, with the run's log and a capture of every call: the
    // text is refused, and neither the failure, nor the log, nor the capture holds any of the names, or an "@".
    private static async Task<DescribeFailure> DescribeNamingNothingAsync(
        string connection,
        string sql,
        params string[] names
    )
    {
        var log = new RecordingLog();
        var (opened, capture) = await Sessions.OpenCapturedAsync(connection, log);
        await using var session = opened.Value.ShouldNotBeNull(opened.Failure?.Descriptor.Id);

        var described = await session.DescribeAsync(Request(sql), TestContext.Current.CancellationToken);

        var failure = ShouldBeRejected(described);
        var held = new[]
        {
            string.Join('\n', failure.Arguments.Concat(failure.ServerLines).Append(failure.Help)),
            string.Join('\n', log.Events.Select(static logged => $"{logged.Name} {string.Join(' ', logged.Members)}")),
            CaptureJson.Write(capture),
        };
        foreach (var text in held)
        {
            text.ShouldNotContain("@");
            foreach (var name in names)
            {
                text.ShouldNotContain(name);
            }
        }

        return failure;
    }

    private static DescribeFailure ShouldBeRejected(Outcome<QueryDescription, DescribeFailure> described)
    {
        described.Value.ShouldBeNull();
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC225");
        failure.Step.ShouldBe(DescribeStep.DescribeColumns);
        return failure;
    }

    private static DescribeRequest Request(string sql) =>
        new(Query, sql, EquatableArray<SqlQueryParameter>.Empty, FamilyDatabases.Dialect);

    // A name of the test's own: the prefix and a GUID, within the 32 characters that MySQL gives a user.
    private static string NewName(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..32];

    // The container's connection as the account, who has a password of the test's own.
    private string ConnectionOf(string user) =>
        new MySqlConnector.MySqlConnectionStringBuilder(server.ConnectionString)
        {
            UserID = user,
            Password = Password,
        }.ConnectionString;

    // An account with a password of the test's own, which the test drops.
    private Task CreateAccountAsync(string user) =>
        server.ExecuteAsync($"CREATE USER '{user}'@'%' IDENTIFIED BY '{Password}'");
}
