using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using Shouldly;
using SqlSource.Tool.Describing;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Logging;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// What of MySqlConnector's own log reaches the run's: the ids listed for their category, and without the exception's
// message.
public sealed class MySqlConnectorRunLoggerTests
{
    private const string DataSource = "MySqlConnector.MySqlDataSource";
    private const string Pool = "MySqlConnector.ConnectionPool";
    private const string Connection = "MySqlConnector.MySqlConnection";

    private readonly RecordingLog _recording = new();

    // Every id that is forwarded, at the level MySqlConnector 3.0.0 writes it.
    public static TheoryData<string, int, LogLevel> Listed =>
        new()
        {
            { DataSource, 1002, LogLevel.Debug },
            { DataSource, 1003, LogLevel.Debug },
            { Pool, 3013, LogLevel.Debug },
            { Pool, 3014, LogLevel.Debug },
            { Pool, 3017, LogLevel.Debug },
            { Pool, 3018, LogLevel.Debug },
            { Connection, 2002, LogLevel.Debug },
            { Connection, 2005, LogLevel.Debug },
            { Connection, 2018, LogLevel.Debug },
            { Connection, 2104, LogLevel.Debug },
        };

    // Ids that are not listed: the messages that name the endpoint or the user, or quote the server's text, and an id
    // that MySqlConnector 3.0.0 does not have.
    public static TheoryData<string, int> NotListed =>
        new()
        {
            { Pool, 3001 },
            { Connection, 2122 },
            { Connection, 2126 },
            { Connection, 2006 },
            { Connection, 2204 },
            { Connection, 2205 },
            { Connection, 0 },
            { DataSource, 0 },
            { Pool, 2999 },
        };

    // The levels that are ever forwarded.
    private static readonly LogLevel[] Forwardable =
    [
        .. Enum.GetValues<LogLevel>().Where(static l => l is >= LogLevel.Debug and < LogLevel.None),
    ];

    [Theory]
    [MemberData(nameof(Listed))]
    public void Log_ListedIdAtItsLevel_IsWritten(string category, int eventId, LogLevel level)
    {
        Write(category, level, "text", eventId: eventId);

        _recording.Events.ShouldHaveSingleItem().Name.ShouldBe(MySqlConnectorRunLogger.EventName);
    }

    [Theory]
    [MemberData(nameof(NotListed))]
    public void Log_IdNotListed_IsDropped(string category, int eventId)
    {
        foreach (var level in Forwardable)
        {
            Write(category, level, "Connecting to db.example:3306", eventId: eventId);
        }

        _recording.Events.ShouldBeEmpty();
    }

    // A listed id is listed for the category that writes it, and a new version that moves it is read again.
    [Theory]
    [InlineData(DataSource, 3013)]
    [InlineData(Pool, 2002)]
    [InlineData(Connection, 1002)]
    [InlineData("MySqlConnector.MySqlCommand", 2002)]
    public void Log_ListedIdOfAnotherCategory_IsDropped(string category, int eventId)
    {
        Write(category, LogLevel.Warning, "text", eventId: eventId);

        _recording.Events.ShouldBeEmpty();
    }

    // MySqlConnector.MySqlCommand writes the command's text and the server's rows, and a category the tool does not
    // know has no listed id: neither is enabled, so MySqlConnector does not build their messages.
    [Theory]
    [InlineData("MySqlConnector.MySqlCommand")]
    [InlineData("MySqlConnector.MySqlBulkCopy")]
    [InlineData("MySqlConnector.Unknown")]
    [InlineData("Npgsql.Command")]
    public void IsEnabled_CategoryWithNoListedId_IsFalseAtEveryLevel(string category)
    {
        var logger = Logger(category);

        Enum.GetValues<LogLevel>().ShouldAllBe(level => !logger.IsEnabled(level));
    }

    [Theory]
    [InlineData(DataSource)]
    [InlineData(Pool)]
    [InlineData(Connection)]
    public void IsEnabled_CategoryWithAListedId_IsTrueFromDebugAndNeverAtTraceOrNone(string category)
    {
        var logger = Logger(category);

        Forwardable.ShouldAllBe(level => logger.IsEnabled(level));
        logger.IsEnabled(LogLevel.Trace).ShouldBeFalse();
        logger.IsEnabled(LogLevel.None).ShouldBeFalse();
    }

    [Theory]
    [InlineData(LogLevel.Trace)]
    [InlineData(LogLevel.None)]
    public void Log_ListedIdAtTraceOrNone_IsDropped(LogLevel level)
    {
        Write(Pool, level, "text", eventId: 3013);

        _recording.Events.ShouldBeEmpty();
    }

    // A level above Critical passes IsEnabled, and no switch names it.
    [Fact]
    public void Log_ListedIdAtALevelThatIsNoMember_Throws() =>
        Should.Throw<UnexpectedEnumValueException>(() => Write(Pool, (LogLevel)7, "text", eventId: 3013));

    // A message that is dropped is never built.
    [Fact]
    public void Log_IdNotListed_DoesNotFormatTheMessage()
    {
        Logger(Connection)
            .Log(
                LogLevel.Debug,
                new EventId(2122),
                "state",
                null,
                (_, _) => throw new InvalidOperationException("formatted")
            );

        _recording.Events.ShouldBeEmpty();
    }

    [Fact]
    public void Log_Message_HasTheMembersInOrder()
    {
        Write(Pool, LogLevel.Information, "Pool 1 has no sessions", eventId: 3013);

        _recording
            .Events.ShouldHaveSingleItem()
            .Members.ShouldBe([
                new("category", Pool),
                new("level", "information"),
                new("eventId", 3013L),
                new("message", "Pool 1 has no sessions"),
                new("exception", LogValue.Null),
            ]);
    }

    [Theory]
    [InlineData(LogLevel.Debug, "debug")]
    [InlineData(LogLevel.Information, "information")]
    [InlineData(LogLevel.Warning, "warning")]
    [InlineData(LogLevel.Error, "error")]
    [InlineData(LogLevel.Critical, "critical")]
    public void Log_Level_IsWrittenInLowerCase(LogLevel level, string word)
    {
        Write(Pool, level, "text", eventId: 3013);

        _recording.Events[0].Members[1].ShouldBe(new LogMember("level", word));
    }

    // The exception's message is the server's or the socket's text, which can name the endpoint, a user or a database.
    [Theory]
    [InlineData(Connection, 2018)]
    [InlineData(Pool, 3014)]
    [InlineData(DataSource, 1002)]
    public void Log_Exception_IsItsTypeAlone(string category, int eventId)
    {
        Write(
            category,
            LogLevel.Error,
            "text",
            new InvalidOperationException("Unable to connect to db.example"),
            eventId
        );

        _recording
            .Events.ShouldHaveSingleItem()
            .Members[4]
            .ShouldBe(new LogMember("exception", "System.InvalidOperationException"));
    }

    [Fact]
    public void Log_MessageThatHoldsTheConnection_IsWrittenWithoutIt()
    {
        var log = new SessionRunLog(_recording, new ConnectionSecret(Secrets.Connection), "mysql.");
        var factory = MySqlConnectorRunLogger.For(log).ShouldNotBeNull();

        factory
            .CreateLogger(Connection)
            .Log(LogLevel.Debug, new EventId(2002), "state", null, (_, _) => "Opening " + Secrets.Connection);

        var (name, members) = _recording.Events.ShouldHaveSingleItem();
        name.ShouldBe("mysql.driver");
        var message = members[3].Value.ShouldBeOfType<LogValue.Text>().Value;
        message.ShouldContain("***");
        message.ShouldNotContain(Secrets.Connection);
    }

    // The list was read from this version's EventIds.cs and LoggerExtensions.cs.  An update of MySqlConnector reads the
    // new version's, adds the ids that are safe and that the describer reaches, and moves this test to it.
    [Fact]
    public void MySqlConnector_Loaded_IsTheVersionTheListWasReadFrom() =>
        MySqlFamilyConnection.DriverVersion.ShouldBe(
            MySqlConnectorRunLogger.WrittenFor,
            "Read the new MySqlConnector's EventIds.cs and its log messages and update the list of "
                + "MySqlConnectorRunLogger."
        );

    [Fact]
    public void BeginScope_AnyState_IsANoOpThatCanBeDisposed()
    {
        var scope = Logger(Pool).BeginScope("state");

        _ = scope.ShouldNotBeNull();
        scope.Dispose();
        _recording.Events.ShouldBeEmpty();
    }

    [Fact]
    public void For_LogThatKeepsNothing_GivesNoFactory()
    {
        MySqlConnectorRunLogger.For(NullRunLog.Instance).ShouldBeNull();
        MySqlConnectorRunLogger
            .For(new SessionRunLog(NullRunLog.Instance, new ConnectionSecret("x"), "mysql."))
            .ShouldBeNull();
    }

    [Fact]
    public void For_LogThatWrites_GivesAFactory() =>
        MySqlConnectorRunLogger.For(new RecordingLog()).ShouldBeOfType<MySqlConnectorRunLogger>();

    private ILogger Logger(string category) =>
        MySqlConnectorRunLogger.For(_recording).ShouldNotBeNull().CreateLogger(category);

    private void Write(string category, LogLevel level, string message, Exception? exception = null, int eventId = 0) =>
        Logger(category).Log(level, new EventId(eventId), "state", exception, (_, _) => message);
}
