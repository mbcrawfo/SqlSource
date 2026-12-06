using System.Threading.Tasks;
using Shouldly;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Logging;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The session's call "prepare" over a capture the test writes: what it asks, what it gives, and the event it writes.
// No driver runs: the connection is a word that MySqlConnector could not open.
public sealed class MySqlFamilyPrepareTests
{
    private const string Query = "GetAccount";

    private static readonly MySqlFamilyPrepareRequest Request = new(
        "SELECT id, name FROM accounts WHERE id = @id",
        ["id"]
    );

    // MySQL 8.4's answer for the request as if it read "SELECT a.id AS account_id, a.name FROM accounts AS a": id INT
    // NOT NULL AUTO_INCREMENT and name VARCHAR(100) NOT NULL of accounts, and the parameter as MySQL types a "?" alone.
    // Each of the first column's names differs from the others, so that a member written from another shows.
    private static readonly MySqlFamilyPrepareAnswer Answered = new(
        1,
        [
            new MySqlFamilyColumnDefinition("app", "a", "accounts", "account_id", "id", 63, 11, 3, 16899, 0),
            new MySqlFamilyColumnDefinition("app", "a", "accounts", "name", "name", 255, 400, 253, 4097, 0),
        ],
        [new MySqlFamilyColumnDefinition("", "", "", "?", "", 63, 21, 8, 128, 0)],
        null
    );

    private static readonly MySqlFamilyPrepareAnswer Refused = new(
        null,
        null,
        null,
        new MySqlFamilyServerError(1146, "42S02", "Table 'app.accounts' doesn't exist")
    );

    private static async Task<(MySqlFamilyPrepareAnswer Answer, RecordingLog Log)> PrepareAsync(
        string engine,
        MySqlFamilyPrepareAnswer answer
    )
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);
        var exchange = MySqlFamilyScript.Answering(
            MySqlFamilyScript.Opened(flavour),
            MySqlFamilyScript.Prepared(Request, answer)
        );
        var log = new RecordingLog();
        var opened = await new MySqlFamilyDescriber(flavour.Dialect).OpenAsync(
            MySqlFamilyScript.Database,
            FixtureReplay.Connection,
            exchange,
            log
        );
        await using var session = opened.Value.ShouldBeOfType<MySqlFamilySession>();

        var given = await session.PrepareAsync(Query, Request, TestContext.Current.CancellationToken);

        exchange.Unused.ShouldBeEmpty();
        return (given, log);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task PrepareAsync_RecordedAnswer_IsGivenAsRecorded(string engine)
    {
        var (answer, _) = await PrepareAsync(engine, Answered);

        answer.Statements.ShouldBe(1);
        answer.Columns.ShouldBe(Answered.Columns);
        answer.Parameters.ShouldBe(Answered.Parameters);
        answer.Error.ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task PrepareAsync_Answered_WritesOneEventOfTheRequestTheCountAndEachDefinition(string engine)
    {
        var (_, log) = await PrepareAsync(engine, Answered);

        var (name, members) = log.Events.ShouldHaveSingleItem();
        name.ShouldBe("prepare");
        RecordingLog
            .NamesOf(members)
            .ShouldBe(["query", "sql", "names", "statements", "columns", "parameters", "durationMs"]);
        RecordingLog.Member(members, "query").ShouldBe((LogValue)Query);
        RecordingLog.Member(members, "sql").ShouldBe((LogValue)Request.Sql);
        RecordingLog.Member(members, "names").ShouldBe(LogValue.ListOfTexts(["id"]));
        RecordingLog.Member(members, "statements").ShouldBe((LogValue)1);
        RecordingLog
            .Member(members, "parameters")
            .ShouldBe(
                LogValue.ListOf([
                    LogValue.MapOf(
                        new("schema", ""),
                        new("table", ""),
                        new("orgTable", ""),
                        new("name", "?"),
                        new("orgName", ""),
                        new("characterSet", 63),
                        new("columnLength", 21),
                        new("type", 8),
                        new("flags", 128),
                        new("decimals", 0)
                    ),
                ])
            );
        var columns = RecordingLog.Member(members, "columns").ShouldBeOfType<LogValue.Items>().Values;
        columns.Count.ShouldBe(2);
        columns[0]
            .ShouldBe(
                LogValue.MapOf(
                    new("schema", "app"),
                    new("table", "a"),
                    new("orgTable", "accounts"),
                    new("name", "account_id"),
                    new("orgName", "id"),
                    new("characterSet", 63),
                    new("columnLength", 11),
                    new("type", 3),
                    new("flags", 16899),
                    new("decimals", 0)
                )
            );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task PrepareAsync_Refused_IsTheErrorAndItsEventHoldsItInPlaceOfTheDefinitions(string engine)
    {
        var (answer, log) = await PrepareAsync(engine, Refused);

        answer.ShouldBe(Refused);
        var (name, members) = log.Events.ShouldHaveSingleItem();
        name.ShouldBe("prepare");
        RecordingLog.NamesOf(members).ShouldBe(["query", "sql", "names", "error", "durationMs"]);
        RecordingLog
            .Member(members, "error")
            .ShouldBe(
                LogValue.MapOf(
                    new("number", 1146),
                    new("sqlState", "42S02"),
                    new("message", "Table 'app.accounts' doesn't exist")
                )
            );
    }
}
