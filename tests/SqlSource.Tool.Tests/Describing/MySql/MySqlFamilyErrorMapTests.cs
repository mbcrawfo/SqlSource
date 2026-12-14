using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The map from a server's error to the failure of a describe: its text, its id, its step, its server line and the help
// that mends it, chosen by the error's number and the engine alone.  Each answer is replayed as the live call writes
// it, its text through ConnectionErrors.TextOf, so a message that names the account never reaches the failure.
public sealed class MySqlFamilyErrorMapTests
{
    private const string Query = "GetAccounts";
    private const string Account = "'sqlsrc_quokka'@'10.0.0.1'";

    private const string GrantHelp =
        "grant the account of the connection string what the query reads, or describe with an account that has it";

    private const string AmbiguousHelp = "name the column with its table or its alias";

    private const string OtherDatabaseHelp =
        "a table is looked up in the connection's database: name a table of another database with its database, "
        + "db.table";

    private const string LockHelp =
        "another session holds a lock on a table the query names, as an ALTER TABLE does; describe again once it ends";

    // A number the server gives, its SQLSTATE, the message as the server words it, the text the failure holds, and the
    // help.  A text that is null is the message itself.
    private sealed record Row(int Number, string State, string Message, string? Text, string? Help);

    // The numbers that every image of both engines gives alike.
    private static readonly Row[] SharedRows =
    [
        new(1064, "42000", "You have an error in your SQL syntax near 'x'", null, null),
        new(1054, "42S22", "Unknown column 'nope' in 'field list'", null, null),
        new(1052, "23000", "Column 'id' in field list is ambiguous", null, AmbiguousHelp),
        new(1146, "42S02", "Table 'app.nope' doesn't exist", null, OtherDatabaseHelp),
        new(
            1142,
            "42000",
            $"SELECT command denied to user {Account} for table 'accounts'",
            ConnectionErrors.TableDenied,
            GrantHelp
        ),
        new(
            1143,
            "42000",
            $"SELECT command denied to user {Account} for column 'id' in table 'accounts'",
            ConnectionErrors.ColumnDenied,
            GrantHelp
        ),
        new(
            1370,
            "42000",
            $"execute command denied to user {Account} for routine 'app.f'",
            ConnectionErrors.RoutineDenied,
            GrantHelp
        ),
        new(
            1044,
            "42000",
            $"Access denied for user {Account} to database 'app'",
            ConnectionErrors.DatabaseDenied,
            GrantHelp
        ),
        new(
            1045,
            "28000",
            $"Access denied for user {Account} (using password: YES)",
            ConnectionErrors.ObjectRefused,
            null
        ),
        new(
            1449,
            "HY000",
            $"The user specified as a definer ({Account}) does not exist",
            ConnectionErrors.DefinerMissing,
            null
        ),
        new(1205, "HY000", "Lock wait timeout exceeded", ConnectionTexts.NoAnswerInTime, LockHelp),
        new(1215, "HY000", "Cannot add foreign key constraint", null, null),
    ];

    private static DescribeRequest Request(MySqlFlavour flavour) =>
        new(Query, "SELECT id FROM accounts", EquatableArray<SqlQueryParameter>.Empty, flavour.Dialect);

    // The describe of a query whose prepare the server answered with the error, over a replay.
    private static async Task<DescribeFailure> FailureOfAsync(
        MySqlFlavour flavour,
        int number,
        string state,
        string message,
        bool open = true
    )
    {
        var request = Request(flavour);
        var error = new MySqlFamilyServerError(number, state, ConnectionErrors.TextOf(number, message, open, flavour));
        var exchange = MySqlFamilyScript.Answering(
            MySqlFamilyScript.Opened(flavour),
            MySqlFamilyScript.Prepared(
                new MySqlFamilyPrepareRequest(request.Sql, []),
                new MySqlFamilyPrepareAnswer(null, null, null, error)
            )
        );
        var opened = await new MySqlFamilyDescriber(flavour.Dialect).OpenAsync(
            MySqlFamilyScript.Database,
            FixtureReplay.Connection,
            exchange
        );
        await using var session = opened.Value.ShouldNotBeNull();

        var described = await session.DescribeAsync(request, TestContext.Current.CancellationToken);

        exchange.Unused.ShouldBeEmpty();
        described.Value.ShouldBeNull();
        return described.Failure.ShouldNotBeNull();
    }

    private static void ShouldBeRejected(
        DescribeFailure failure,
        int number,
        string state,
        string text,
        string? help,
        params string[] secrets
    )
    {
        failure.Descriptor.Id.ShouldBe("SQLSRC225");
        failure.Step.ShouldBe(DescribeStep.DescribeColumns);
        failure.Arguments.ShouldBe([Query, text]);
        failure.ServerLines.ShouldBe([$"Error {number} ({state}): {text}"]);
        failure.Help.ShouldBe(help);
        foreach (var secret in secrets)
        {
            Failures.TextsOf(failure).ShouldAllBe(line => !line.Contains(secret, System.StringComparison.Ordinal));
        }
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_NumberOfBothEngines_IsItsTextIdStepAndHelp(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        foreach (var row in SharedRows)
        {
            var failure = await FailureOfAsync(flavour, row.Number, row.State, row.Message);

            ShouldBeRejected(failure, row.Number, row.State, row.Text ?? row.Message, row.Help, "sqlsrc_quokka");
        }
    }

    // A connection that is no longer open is lost whatever the number says, and no help mends it.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_LostConnectionWithTheNumberOfALockWait_IsTheLostConnectionWithNoHelp(string engine)
    {
        var failure = await FailureOfAsync(
            MySqlFamilyScript.FlavourOf(engine),
            1205,
            "HY000",
            "Lock wait timeout exceeded",
            open: false
        );

        ShouldBeRejected(failure, 1205, "HY000", ConnectionTexts.LostConnection, null);
    }

    // A number of one engine alone has its row's text and help on that engine, and the message and no help on the
    // other.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_NumberOfOneEngine_IsItsRowOnThatEngineAndTheMessageOnTheOther(string engine)
    {
        var own = MySqlFamilyScript.FlavourOf(engine);
        var other = own == MySqlFlavour.MySql ? MySqlFlavour.MariaDb : MySqlFlavour.MySql;

        foreach (var row in own.ServerErrors)
        {
            var failure = await FailureOfAsync(own, row.Number, "HY000", $"a message naming {Account}");
            ShouldBeRejected(failure, row.Number, "HY000", row.Text, row.Help, "sqlsrc_quokka");
        }

        foreach (var row in own.ServerErrors)
        {
            var failure = await FailureOfAsync(other, row.Number, "HY000", "a message of the other engine");
            ShouldBeRejected(failure, row.Number, "HY000", "a message of the other engine", null);
        }
    }

    // A database the account cannot open is refused at open, and the text is the describer's, never the server's.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_DatabaseRefused_IsSqlsrc224WithTheOpenHelp(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);
        var exchange = MySqlFamilyScript.Answering(
            new MySqlFamilyOpenAnswer(
                null,
                null,
                null,
                null,
                null,
                new MySqlFamilyServerError(1044, "42000", ConnectionErrors.TextAtOpen(1044, handshakeFailed: false))
            )
        );

        var opened = await new MySqlFamilyDescriber(flavour.Dialect).OpenAsync(
            MySqlFamilyScript.Database,
            FixtureReplay.Connection,
            exchange
        );

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC224");
        failure.ServerLines.ShouldBe([$"Error 1044 (42000): {ConnectionErrors.DatabaseRefused}"]);
        failure.Help.ShouldBe(MySqlFamilyErrors.OpenHelp);
    }
}
