using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using MySqlConnector;
using Shouldly;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// The session's prepare against a real server of either engine: what the reflection reads, that a prepared text runs
// nothing, that a name out of a text cannot run through the describer's own SQL, and that no statement stays open.
[Collection(UsesFamily.Name)]
public sealed class PrepareTests(FamilyDatabases server)
{
    // An alias that ends a string written unescaped and drops the canary, as a derived table of a user's text may be
    // named: on MariaDB it arrives as a table's name, which the describer's own SQL will look up.
    private const string Alias = @"\'; DROP TABLE victim; -- ";

    private const string Query = "Canary";

    // The number of latin1's default collation, which a column read under a latin1 connection carries.
    private const int Latin1 = 8;

    // The protocol's types of an INT and a VARCHAR.
    private const int LongType = 3;
    private const int VarStringType = 253;

    // The reflection, on a real connection: the definitions of two columns, the first under an alias of its own and of
    // its table's, so that each name differs from its own, with their schema and types, and one of the parameter.
    [Fact]
    public async Task PrepareAsync_AliasedSelectOfTwoColumnsWithAParameter_ReadsEachNameApartFromItsOwn()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var read = await session.Connection.PrepareAsync(
            "SELECT a.id AS account_id, a.name FROM accounts AS a WHERE a.id = @id",
            ["id"],
            TestContext.Current.CancellationToken
        );

        read.Statements.ShouldBe(1);
        read.Columns.Select(static column => column.Name).ShouldBe(["account_id", "name"]);
        read.Columns.Select(static column => column.OrgName).ShouldBe(["id", "name"]);
        read.Columns.Select(static column => column.Table).ShouldBe(["a", "a"]);
        read.Columns.Select(static column => column.OrgTable).ShouldBe(["accounts", "accounts"]);
        read.Columns.Select(static column => column.Schema).ShouldBe([session.Database, session.Database]);
        read.Columns.Select(static column => column.Type).ShouldBe([LongType, VarStringType]);
        _ = read.Parameters.ShouldHaveSingleItem();
    }

    // A text the driver splits into two statements gives their count alone.
    [Fact]
    public async Task PrepareAsync_TwoStatements_GivesTheCountAlone()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var answer = await PrepareAsync(session, "SELECT id FROM accounts; SELECT id FROM victim");

        answer.ShouldBe(new MySqlFamilyPrepareAnswer(2, [], [], null));
    }

    [Fact]
    public async Task PrepareAsync_InsertIntoTheCanary_LeavesItWithNoRow()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var answer = await PrepareAsync(session, "INSERT INTO victim (id) VALUES (1)");

        answer.Error.ShouldBeNull();
        answer.Statements.ShouldBe(1);
        answer.Columns.ShouldBeEmpty();
        (await CountAsync("SELECT COUNT(*) FROM victim")).ShouldBe(0);
    }

    [Fact]
    public async Task PrepareAsync_DropTheCanary_LeavesTheTable()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var answer = await PrepareAsync(session, "DROP TABLE victim");

        answer.Error.ShouldBeNull();
        (await VictimsAsync()).ShouldBe(1);
    }

    // Under the default string the alias reaches the session as a column's table, and an own command that carries it
    // as a value is prepared, so it travels in the binary protocol and comes back as it went.  Under
    // NoBackslashEscapes=true, where the driver would write it unescaped, the session does not open:
    // SessionTests.OpenAsync_NoBackslashEscapesOnAServerWithoutTheMode_IsSqlsrc301AndTheCanaryStays.
    [Fact]
    public async Task PrepareAsync_AliasOfADerivedTableThatEndsAString_ArrivesAsTheTableAndRoundTripsAsAValue()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var answer = await PrepareAsync(session, $"SELECT id FROM (SELECT id FROM accounts) AS `{Alias}`");
        answer.Error.ShouldBeNull();
        answer.Columns.ShouldNotBeNull().ShouldHaveSingleItem().Table.ShouldBe(Alias);

        (await OwnValueAsync(session, Alias)).ShouldBe(Alias);
        (await VictimsAsync()).ShouldBe(1);
    }

    // The server's count of prepared statements is the same after a prepare as before it, and after one it refused
    // whose first statement it had prepared: the reset closes every statement of the session.
    [Fact]
    public async Task PrepareAsync_AnsweredAndRefused_LeavesNoStatementOpen()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        var before = await PreparedStatementsAsync();

        (await PrepareAsync(session, "SELECT id, name FROM accounts WHERE id = @id", "id")).Error.ShouldBeNull();
        (await PreparedStatementsAsync()).ShouldBe(before);

        _ = (await PrepareAsync(session, "SELECT id FROM accounts; SELECT nope FROM accounts")).Error.ShouldNotBeNull();
        (await PreparedStatementsAsync()).ShouldBe(before);
    }

    // An own command that carries a value is prepared, and disposing it resets the session, so its statement is
    // closed too.
    [Fact]
    public async Task OwnCommandAsync_WithAValueDisposed_LeavesNoStatementOpen()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        var before = await PreparedStatementsAsync();

        (await OwnValueAsync(session, "x")).ShouldBe("x");

        (await PreparedStatementsAsync()).ShouldBe(before);
    }

    // The driver's map of prepared texts is emptied at every reset: a text prepared again is sent again and reads the
    // table as it is now, not the first prepare's definitions.
    [Fact]
    public async Task PrepareAsync_SameTextAfterTheTableChanged_ReadsTheTableAsItIsNow()
    {
        const string Table = "sqlsrc_prepare_again";
        await server.ExecuteAsync($"DROP TABLE IF EXISTS {Table}; CREATE TABLE {Table} (a INT)");
        try
        {
            await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
            var text = $"SELECT * FROM {Table}";
            (await PrepareAsync(session, text)).Columns.ShouldNotBeNull().Count.ShouldBe(1);

            await server.ExecuteAsync($"ALTER TABLE {Table} ADD COLUMN b INT");

            (await PrepareAsync(session, text)).Columns.ShouldNotBeNull().Count.ShouldBe(2);
        }
        finally
        {
            await server.ExecuteAsync($"DROP TABLE IF EXISTS {Table}");
        }
    }

    // A text of an own command executed again after a reset is prepared again, not run as the statement the reset
    // closed, which the server would refuse with 1243.
    [Fact]
    public async Task OwnCommandAsync_SameTextWithAValueTwice_RunsBothTimes()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        (await OwnValueAsync(session, "first")).ShouldBe("first");
        (await OwnValueAsync(session, "second")).ShouldBe("second");
    }

    // A reset puts the session's variables back to the server's, so a prepare sets the session's bound of a lock wait
    // again, and a mode the session changed is the global one after it.
    [Fact]
    public async Task PrepareAsync_SessionChangedBefore_IsResetToTheGlobalStateWithTheBoundOfALockWait()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        _ = await OwnRowAsync(session, "SET SESSION sql_mode = 'ANSI_QUOTES'");

        (await PrepareAsync(session, "SELECT id FROM accounts")).Error.ShouldBeNull();

        var row = await OwnRowAsync(
            session,
            "SELECT @@SESSION.sql_mode = @@GLOBAL.sql_mode, @@SESSION.lock_wait_timeout"
        );
        row.ShouldBe(["1", "30"]);
    }

    // MySQL's reset puts the connection's character set back to the server's global one, which MySqlConnector does not
    // follow: on a server whose global is latin1, a prepare after it would read a utf8mb4 column as latin1 and refuse a
    // name that is not ASCII.  The session sets utf8mb4 again after every reset, and open records the collation the
    // prepares run under.
    [Fact]
    public async Task PrepareAsync_ServerWhoseGlobalCharacterSetIsLatin1_ReadsUtf8mb4()
    {
        var globals = await ScalarsAsync(
            "SELECT @@GLOBAL.character_set_client, @@GLOBAL.character_set_results, @@GLOBAL.collation_connection"
        );
        await server.ExecuteAsync(
            "SET GLOBAL character_set_client = 'latin1', GLOBAL character_set_results = 'latin1', "
                + "GLOBAL collation_connection = 'latin1_swedish_ci'"
        );
        try
        {
            await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

            var answer = await PrepareAsync(session, "SELECT name AS `naïve` FROM accounts");

            var column = answer.Columns.ShouldNotBeNull().ShouldHaveSingleItem();
            column.Name.ShouldBe("naïve");
            column.ColumnLength.ShouldBe(400);
            column.CharacterSet.ShouldNotBe(Latin1);
            var collation = (
                await OwnRowAsync(session, "SELECT @@SESSION.collation_connection")
            ).ShouldHaveSingleItem();
            collation.ShouldStartWith("utf8mb4");
            session
                .Server.Settings.Single(static setting => setting.Name == "collation_connection")
                .Value.ShouldBe(collation);
        }
        finally
        {
            await server.ExecuteAsync(
                $"SET GLOBAL character_set_client = '{globals[0]}', GLOBAL character_set_results = '{globals[1]}', "
                    + $"GLOBAL collation_connection = '{globals[2]}'"
            );
        }
    }

    // init_connect runs for an account without SUPER at connect, and a reset does not run it again: open reads its
    // answer under it, then resets, so every prepare, the first included, runs under the global sql_mode, and open
    // records the collation after the reset, the one the prepares run under.  Under init_connect's ANSI_QUOTES, "x"
    // would be a column.
    [Fact]
    public async Task PrepareAsync_AccountWithAnInitConnect_RunsTheFirstPrepareUnderTheGlobalState()
    {
        const string User = "sqlsrc_init_connect";
        const string Password = "sqlsrc-Init-1";
        var database = (await ScalarsAsync("SELECT DATABASE()")).ShouldHaveSingleItem();
        var initConnect = (await ScalarsAsync("SELECT @@GLOBAL.init_connect")).ShouldHaveSingleItem();
        await server.ExecuteAsync(
            $"DROP USER IF EXISTS '{User}'@'%'; CREATE USER '{User}'@'%' IDENTIFIED BY '{Password}'; "
                + $"GRANT ALL ON `{database}`.* TO '{User}'@'%'; "
                + "SET GLOBAL init_connect = 'SET SESSION sql_mode = ''ANSI_QUOTES'', "
                + "SESSION collation_connection = ''utf8mb4_bin'''"
        );
        try
        {
            var connection = new MySqlConnectionStringBuilder(server.ConnectionString)
            {
                UserID = User,
                Password = Password,
            };
            await using var session = await Sessions.OpenSessionAsync(connection.ConnectionString);

            var answer = await PrepareAsync(session, "SELECT \"x\" AS c1");

            answer.Error.ShouldBeNull();
            session.Server.Settings.Single(static setting => setting.Name == "sql_mode").Value.ShouldBe("ANSI_QUOTES");
            var collation = (
                await OwnRowAsync(session, "SELECT @@SESSION.collation_connection")
            ).ShouldHaveSingleItem();
            collation.ShouldNotBe("utf8mb4_bin");
            session
                .Server.Settings.Single(static setting => setting.Name == "collation_connection")
                .Value.ShouldBe(collation);
        }
        finally
        {
            await server.ExecuteAsync(
                $"SET GLOBAL init_connect = '{initConnect.Replace("'", "''", StringComparison.Ordinal)}'; "
                    + $"DROP USER IF EXISTS '{User}'@'%'"
            );
        }
    }

    // A session the server ended is a lost connection, which the driver reports as no MySqlException, and so is every
    // later call on it: neither ends the run as a bug.
    [Fact]
    public async Task PrepareAsync_SessionTheServerKilled_IsTheLostConnectionAndSoIsTheNextCall()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        var id = (await OwnRowAsync(session, "SELECT CONNECTION_ID()")).ShouldHaveSingleItem();
        await server.ExecuteAsync("KILL " + id);

        var first = await PrepareAsync(session, "SELECT id FROM accounts");
        var next = await PrepareAsync(session, "SELECT name FROM accounts");

        first.Error.ShouldNotBeNull().Message.ShouldBe(ConnectionTexts.LostConnection);
        next.Error.ShouldBe(new MySqlFamilyServerError(0, null, ConnectionTexts.LostConnection));
    }

    // An error of the server after open keeps its number, its SQLSTATE and, for a text it refused, its message.
    [Fact]
    public async Task PrepareAsync_UnknownColumn_IsTheServersErrorWithItsMessage()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var error = (await PrepareAsync(session, "SELECT nope FROM accounts")).Error.ShouldNotBeNull();

        error.Number.ShouldBe(1054);
        error.SqlState.ShouldBe("42S22");
        error.Message.ShouldContain("nope");
    }

    private static Task<MySqlFamilyPrepareAnswer> PrepareAsync(
        MySqlFamilySession session,
        string sql,
        params string[] parameters
    ) =>
        session.PrepareAsync(
            Query,
            new MySqlFamilyPrepareRequest(sql, parameters),
            TestContext.Current.CancellationToken
        );

    // The value an own command that carries it reads back.
    private static async Task<string> OwnValueAsync(MySqlFamilySession session, string value)
    {
        var token = TestContext.Current.CancellationToken;
        await using var command = await session.Connection.OwnCommandAsync(
            "SELECT @value",
            [new MySqlParameter("@value", value)],
            token
        );
        await using var reader = await command.ExecuteReaderAsync(token);
        (await reader.ReadAsync(token)).ShouldBeTrue();
        return reader.GetString(0);
    }

    // The first row of an own command of no value, each value as text; none for a statement without rows.
    private static async Task<IReadOnlyList<string>> OwnRowAsync(MySqlFamilySession session, string sql)
    {
        var token = TestContext.Current.CancellationToken;
        await using var command = await session.Connection.OwnCommandAsync(sql, [], token);
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token))
        {
            return [];
        }

        return
        [
            .. Enumerable
                .Range(0, reader.FieldCount)
                .Select(column => Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture) ?? ""),
        ];
    }

    // The first row of a statement of the test's own, on a plain connection of the container's database, as text.
    private async Task<IReadOnlyList<string>> ScalarsAsync(string sql)
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = new MySqlConnection(server.ConnectionString);
        await connection.OpenAsync(token);
        await using var command = new MySqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        (await reader.ReadAsync(token)).ShouldBeTrue();
        return
        [
            .. Enumerable
                .Range(0, reader.FieldCount)
                .Select(column => Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture) ?? ""),
        ];
    }

    private Task<long> VictimsAsync() =>
        CountAsync(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'victim'"
        );

    private async Task<long> CountAsync(string sql) =>
        Convert.ToInt64(await server.ScalarAsync(sql), CultureInfo.InvariantCulture);

    // The server's count of the statements prepared on every session, on a plain connection that prepares none.
    private async Task<long> PreparedStatementsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = new MySqlConnection(server.ConnectionString);
        await connection.OpenAsync(token);
        await using var command = new MySqlCommand("SHOW GLOBAL STATUS LIKE 'Prepared_stmt_count'", connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        (await reader.ReadAsync(token)).ShouldBeTrue();
        return Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture);
    }
}
