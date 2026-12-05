using System;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The session over a capture the test writes: what the session makes of the server's version, its settings, the
// connection's NoBackslashEscapes and an error, at "open".  No driver runs: the connection is a word that
// MySqlConnector could not open.
public sealed class MySqlFamilySessionTests
{
    private const string OpenHelp =
        "check that the server is running, and that the connection string names it, a user it accepts and the database";

    private const string RemoveTheOptionHelp =
        "remove NoBackslashEscapes from the connection string: without it no string parameter can end its literal";

    private static async Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
        MySqlFlavour flavour,
        MySqlFamilyOpenAnswer answer
    )
    {
        var exchange = MySqlFamilyScript.Answering(answer);
        var opened = await new MySqlFamilyDescriber(flavour.Dialect).OpenAsync(
            MySqlFamilyScript.Database,
            FixtureReplay.Connection,
            exchange
        );
        exchange.Unused.ShouldBeEmpty();
        return opened;
    }

    // The answer of a server of the flavour with its default settings, but the modes and the option given.
    private static MySqlFamilyOpenAnswer WithModes(
        MySqlFlavour flavour,
        string session,
        string global,
        bool? noBackslashEscapes
    )
    {
        var opened = MySqlFamilyScript.Opened(flavour);
        return opened with
        {
            Settings = MySqlFamilyScript.Settings(session, global, opened.Settings![2].Value),
            NoBackslashEscapes = noBackslashEscapes,
        };
    }

    [Fact]
    public async Task OpenAsync_MySql_OpensWithTheVersionTheDriverAndTheThreeSettings()
    {
        var opened = await OpenAsync(MySqlFlavour.MySql, MySqlFamilyScript.MySqlOpened);

        await using var session = opened.Value.ShouldNotBeNull();
        session.Server.Version.ShouldBe("8.4.13");
        session.Server.Driver.ShouldBe("MySqlConnector");
        session.Server.DriverVersion.ShouldBe("3.0.0");
        session.Server.Settings.ShouldBe([
            new ServerSetting("sql_mode", MySqlFamilyScript.MySqlModes),
            new ServerSetting("GLOBAL.sql_mode", MySqlFamilyScript.MySqlModes),
            new ServerSetting("collation_connection", "utf8mb4_0900_ai_ci"),
        ]);
    }

    [Fact]
    public async Task OpenAsync_MariaDb_OpensWithTheVersionTheDriverAndTheThreeSettings()
    {
        var opened = await OpenAsync(MySqlFlavour.MariaDb, MySqlFamilyScript.MariaDbOpened);

        await using var session = opened.Value.ShouldNotBeNull();
        session.Server.Version.ShouldBe("12.3.4-MariaDB-ubu2404");
        session.Server.Driver.ShouldBe("MySqlConnector");
        session.Server.DriverVersion.ShouldBe("3.0.0");
        session.Server.Settings.ShouldBe([
            new ServerSetting("sql_mode", MySqlFamilyScript.MariaDbModes),
            new ServerSetting("GLOBAL.sql_mode", MySqlFamilyScript.MariaDbModes),
            new ServerSetting("collation_connection", "utf8mb4_uca1400_ai_ci"),
        ]);
    }

    // DATABASE() is kept for the origins of a later describe, and is null when the connection names no database.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_Opened_KeepsTheSessionsDatabase(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var named = await OpenAsync(flavour, MySqlFamilyScript.Opened(flavour));
        var unnamed = await OpenAsync(flavour, MySqlFamilyScript.Opened(flavour) with { Database = null });

        await using var withDatabase = named.Value.ShouldNotBeNull();
        await using var withoutDatabase = unnamed.Value.ShouldNotBeNull();
        withDatabase.ShouldBeOfType<MySqlFamilySession>().Database.ShouldBe("app");
        withoutDatabase.ShouldBeOfType<MySqlFamilySession>().Database.ShouldBeNull();
    }

    [Fact]
    public async Task OpenAsync_MariaDbServerToTheMySqlDescriber_IsSqlsrc300()
    {
        var opened = await OpenAsync(MySqlFlavour.MySql, MySqlFamilyScript.MariaDbOpened);

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC300");
        failure.Arguments.ShouldBe(["app", "MariaDB", "12.3.4-MariaDB-ubu2404", "mysql"]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBeEmpty();
        Failures
            .MessageOf(failure)
            .ShouldBe(
                "The database 'app' runs MariaDB 12.3.4-MariaDB-ubu2404, and its queries are in the dialect 'mysql'"
            );
        failure.Help.ShouldBe(
            "describe against a MySQL server, or set the dialect of the database's files to 'mariadb'"
        );
    }

    [Fact]
    public async Task OpenAsync_MySqlServerToTheMariaDbDescriber_IsSqlsrc300()
    {
        var opened = await OpenAsync(MySqlFlavour.MariaDb, MySqlFamilyScript.MySqlOpened);

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC300");
        failure.Arguments.ShouldBe(["app", "MySQL", "8.4.13", "mariadb"]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBeEmpty();
        Failures
            .MessageOf(failure)
            .ShouldBe("The database 'app' runs MySQL 8.4.13, and its queries are in the dialect 'mariadb'");
        failure.Help.ShouldBe(
            "describe against a MariaDB server, or set the dialect of the database's files to 'mysql'"
        );
    }

    // MariaDB 10.6 is below MariaDB's floor and above MySQL's: the server is another engine before it is too old.
    [Fact]
    public async Task OpenAsync_MariaDbBelowItsFloorToTheMySqlDescriber_IsSqlsrc300()
    {
        var opened = await OpenAsync(
            MySqlFlavour.MySql,
            MySqlFamilyScript.MariaDbOpened with
            {
                Version = "10.6.18-MariaDB",
            }
        );

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC300");
        failure.Arguments.ShouldBe(["app", "MariaDB", "10.6.18-MariaDB", "mysql"]);
    }

    [Fact]
    public async Task OpenAsync_MySqlBelowTheFloor_IsSqlsrc235()
    {
        var opened = await OpenAsync(MySqlFlavour.MySql, MySqlFamilyScript.MySqlOpened with { Version = "8.0.36" });

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC235");
        failure.Arguments.ShouldBe(["app", "MySQL", "8.0.36", "8.4"]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBeEmpty();
        Failures
            .MessageOf(failure)
            .ShouldBe("The database 'app' runs MySQL 8.0.36, and the tool supports 8.4 and later");
        failure.Help.ShouldBe("upgrade the server, or describe against a database of MySQL 8.4 or later");
    }

    [Fact]
    public async Task OpenAsync_MariaDbBelowTheFloor_IsSqlsrc235()
    {
        var opened = await OpenAsync(
            MySqlFlavour.MariaDb,
            MySqlFamilyScript.MariaDbOpened with
            {
                Version = "10.6.18-MariaDB",
            }
        );

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC235");
        failure.Arguments.ShouldBe(["app", "MariaDB", "10.6.18-MariaDB", "10.11"]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBeEmpty();
        Failures
            .MessageOf(failure)
            .ShouldBe("The database 'app' runs MariaDB 10.6.18-MariaDB, and the tool supports 10.11 and later");
        failure.Help.ShouldBe("upgrade the server, or describe against a database of MariaDB 10.11 or later");
    }

    [Fact]
    public async Task OpenAsync_MySqlAtTheFloor_Opens()
    {
        var opened = await OpenAsync(MySqlFlavour.MySql, MySqlFamilyScript.MySqlOpened with { Version = "8.4.0" });

        await using var session = opened.Value.ShouldNotBeNull();
        session.Server.Version.ShouldBe("8.4.0");
    }

    [Fact]
    public async Task OpenAsync_MariaDbAtTheFloor_Opens()
    {
        var opened = await OpenAsync(
            MySqlFlavour.MariaDb,
            MySqlFamilyScript.MariaDbOpened with
            {
                Version = "10.11.2-MariaDB",
            }
        );

        await using var session = opened.Value.ShouldNotBeNull();
        session.Server.Version.ShouldBe("10.11.2-MariaDB");
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_ErrorAnswered_IsSqlsrc224WithTheFixedLine(string engine)
    {
        var error = new MySqlFamilyServerError(1045, "28000", "the server refused the login");

        var opened = await OpenAsync(
            MySqlFamilyScript.FlavourOf(engine),
            new MySqlFamilyOpenAnswer(null, null, null, null, null, error)
        );

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC224");
        failure.Arguments.ShouldBe(["app"]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBe(["Error 1045 (28000): the server refused the login"]);
        failure.Help.ShouldBe(OpenHelp);
    }

    // The option makes the driver write a backslash raw, so on a session without the mode a value ends its string.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_OptionWithoutTheSessionsMode_IsSqlsrc301(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var opened = await OpenAsync(flavour, WithModes(flavour, "STRICT_TRANS_TABLES", "NO_BACKSLASH_ESCAPES", true));

        ShouldBeTheEscapesRefusal(opened);
    }

    // A connection that a pool hands out again has been reset to the global mode, which init_connect does not change.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_OptionWithoutTheGlobalMode_IsSqlsrc301(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        var opened = await OpenAsync(flavour, WithModes(flavour, "NO_BACKSLASH_ESCAPES", "STRICT_TRANS_TABLES", true));

        ShouldBeTheEscapesRefusal(opened);
    }

    // A mode is compared by its whole name: one whose name holds NO_BACKSLASH_ESCAPES is not it.
    [Fact]
    public async Task OpenAsync_OptionWithAModeThatOnlyHoldsTheName_IsSqlsrc301()
    {
        var opened = await OpenAsync(
            MySqlFlavour.MySql,
            WithModes(MySqlFlavour.MySql, "XNO_BACKSLASH_ESCAPES", "NO_BACKSLASH_ESCAPES", true)
        );

        ShouldBeTheEscapesRefusal(opened);
    }

    // A mode the answer does not hold is not known to have NO_BACKSLASH_ESCAPES.
    [Fact]
    public async Task OpenAsync_OptionWithoutTheModesSettings_IsSqlsrc301()
    {
        var opened = await OpenAsync(
            MySqlFlavour.MySql,
            MySqlFamilyScript.MySqlOpened with
            {
                Settings = [new MySqlFamilySetting("collation_connection", MySqlFamilyScript.MySqlCollation)],
                NoBackslashEscapes = true,
            }
        );

        ShouldBeTheEscapesRefusal(opened);
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_OptionWithBothModes_Opens(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);
        const string Modes = "STRICT_TRANS_TABLES,NO_BACKSLASH_ESCAPES,NO_ENGINE_SUBSTITUTION";

        var opened = await OpenAsync(flavour, WithModes(flavour, Modes, "NO_BACKSLASH_ESCAPES", true));

        await using var session = opened.Value.ShouldNotBeNull();
        session.Server.Settings[0].ShouldBe(new ServerSetting("sql_mode", Modes));
    }

    // Without the option no value can end its string, whatever the modes; a capture recorded without the member reads
    // it as null, which is the same.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_NoOption_OpensWithTheModesOrWithout(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        foreach (var option in new bool?[] { false, null })
        {
            var withModes = await OpenAsync(
                flavour,
                WithModes(flavour, "NO_BACKSLASH_ESCAPES", "NO_BACKSLASH_ESCAPES", option)
            );
            var withoutModes = await OpenAsync(flavour, WithModes(flavour, "", "STRICT_TRANS_TABLES", option));

            await using var withModesSession = withModes.Value.ShouldNotBeNull();
            await using var withoutModesSession = withoutModes.Value.ShouldNotBeNull();
        }
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task DescribeAsync_OpenedSession_ThrowsUntilItIsFilled(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);
        var opened = await OpenAsync(flavour, MySqlFamilyScript.Opened(flavour));
        await using var session = opened.Value.ShouldNotBeNull();

        var exception = await Should.ThrowAsync<NotSupportedException>(() =>
            session.DescribeAsync(
                new DescribeRequest("GetUser", "SELECT 1", EquatableArray<SqlQueryParameter>.Empty, flavour.Dialect),
                TestContext.Current.CancellationToken
            )
        );

        exception.Message.ShouldContain("1-5b");
    }

    private static void ShouldBeTheEscapesRefusal(Outcome<IDescribeSession, DescribeFailure> opened)
    {
        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC301");
        failure.Arguments.ShouldBe(["app"]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBeEmpty();
        Failures
            .MessageOf(failure)
            .ShouldBe(
                "The connection of the database 'app' sets NoBackslashEscapes, and the server's sql_mode lacks "
                    + "NO_BACKSLASH_ESCAPES"
            );
        failure.Help.ShouldBe(RemoveTheOptionHelp);
    }
}
