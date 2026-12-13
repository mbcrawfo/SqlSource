using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MySqlConnector;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// A session against a real server of either engine: what "open" knows of it, and each way a session is not opened.
// MySqlConnector's and the server's own texts name the user, the client's address and the database, so a failure keeps
// the error's number and a fixed text alone.
[Collection(UsesFamily.Name)]
public sealed class SessionTests(FamilyDatabases server)
{
    // The mode of sql_mode under which a backslash in a string is itself, which the images' default modes lack.
    private const string NoBackslashEscapesMode = "NO_BACKSLASH_ESCAPES";

    // The version, the driver and the settings are those that a plain connection of the test reads on the same server:
    // VERSION(), which leaves out the hotfix part of MySQL's tag that the registry of images holds.
    [Fact]
    public async Task OpenAsync_Container_GivesTheVersionTheDriverAndTheSettings()
    {
        var read = await ReadAsync(
            "SELECT VERSION(), @@SESSION.sql_mode, @@GLOBAL.sql_mode, @@SESSION.collation_connection"
        );

        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        var opened = session.Server;
        opened.Version.ShouldBe(read[0]);
        opened.Driver.ShouldBe("MySqlConnector");
        opened.DriverVersion.ShouldBe(LoadedMySqlConnectorVersion());
        opened.Settings.ShouldBe([
            new ServerSetting("sql_mode", read[1]),
            new ServerSetting("GLOBAL.sql_mode", read[2]),
            new ServerSetting("collation_connection", read[3]),
        ]);
    }

    // The registry's version of the image the run's server is, as SessionVersionOf cuts it, is the version a session
    // reads: what FixtureVersionTests holds the recorded cases to, with no server, rests on it.
    [Fact]
    public async Task OpenAsync_Container_GivesTheRegistrysVersionAsTheSessionReadsIt()
    {
        var registered = FamilyDatabases.Images.VersionOf(FamilyDatabases.Images.Image).ShouldNotBeNull();

        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        session.Server.Version.ShouldBe(FamilyDatabases.SessionVersionOf(registered));
    }

    // The server's own bound of a wait on a metadata lock is a year on MySQL and a day on MariaDB, and nothing of the
    // driver bounds one: "open" sets it to 30 seconds for the session.
    [Fact]
    public async Task OpenAsync_Container_BoundsTheSessionsWaitOnAMetadataLockTo30Seconds()
    {
        var token = TestContext.Current.CancellationToken;
        (await ReadAsync("SELECT @@SESSION.lock_wait_timeout")).ShouldHaveSingleItem().ShouldNotBe("30");

        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);

        await using var command = await session.Connection.OwnCommandAsync(
            "SELECT @@SESSION.lock_wait_timeout",
            [],
            token
        );
        await using var reader = await command.ExecuteReaderAsync(token);
        (await reader.ReadAsync(token)).ShouldBeTrue();
        Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture).ShouldBe(30);
    }

    // A file of the other engine's dialect describes nothing against this server: its describer refuses it, naming the
    // engine and the version the server reports.
    [Fact]
    public async Task OpenAsync_DescriberOfTheOtherDialect_IsSqlsrc300()
    {
        var version = (await ReadAsync("SELECT VERSION()"))[0];

        var opened = await Sessions.OpenAsync(server.ConnectionString, dialect: Sessions.OtherDialect);

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC300");
        failure.Arguments.ShouldBe([
            FamilyDatabases.Database,
            FamilyDatabases.Images.Product,
            version,
            SqlDialectName.Canonical(Sessions.OtherDialect),
        ]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBeEmpty();
    }

    // Under NoBackslashEscapes the driver writes a backslash of an unprepared value raw, which on a session without the
    // mode lets a value end its string: the describer refuses the connection string, and nothing it sent dropped the
    // canary.
    [Fact]
    public async Task OpenAsync_NoBackslashEscapesOnAServerWithoutTheMode_IsSqlsrc301AndTheCanaryStays()
    {
        var modes = await ReadAsync("SELECT @@SESSION.sql_mode, @@GLOBAL.sql_mode");
        foreach (var mode in modes)
        {
            mode.Split(',').ShouldNotContain(NoBackslashEscapesMode);
        }

        var connection = new MySqlConnectionStringBuilder(server.ConnectionString) { NoBackslashEscapes = true };

        var opened = await Sessions.OpenAsync(connection.ConnectionString);

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC301");
        failure.Arguments.ShouldBe([FamilyDatabases.Database]);
        failure.Step.ShouldBeNull();
        failure.ServerLines.ShouldBeEmpty();
        var victims = await ReadAsync(
            "SELECT COUNT(*) FROM information_schema.TABLES "
                + "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'victim'"
        );
        victims.ShouldHaveSingleItem().ShouldBe("1");
    }

    // The server's message names the user and the client's address.
    [Fact]
    public async Task OpenAsync_WrongPassword_IsSqlsrc224WithNoPartOfTheValue()
    {
        var connection = new MySqlConnectionStringBuilder(server.ConnectionString) { Password = Secrets.Marker };

        var failure = await ShouldNotOpenAsync(connection);

        failure.ServerLines.ShouldBe(["Error 1045 (28000): the server refused the login"]);
    }

    // The server's message names the database.
    [Fact]
    public async Task OpenAsync_MissingDatabase_IsSqlsrc224WithNoPartOfTheValue()
    {
        var connection = new MySqlConnectionStringBuilder(server.ConnectionString) { Database = "sqlsrc_nope" };

        var failure = await ShouldNotOpenAsync(connection);

        failure.ServerLines.ShouldBe(["Error 1049 (42000): the server has no such database"]);
    }

    // A port that a listener of the test held and let go, on which nothing listens: MySqlConnector's 1042, which has no
    // SQLSTATE and says nothing of why.
    [Fact]
    public async Task OpenAsync_PortWhereNothingListens_IsSqlsrc224WithNoPartOfTheValue()
    {
        var connection = new MySqlConnectionStringBuilder(server.ConnectionString)
        {
            Server = IPAddress.Loopback.ToString(),
            Port = FreePort(),
        };

        var failure = await ShouldNotOpenAsync(connection);

        failure.ServerLines.ShouldBe(["Error 1042: MySqlConnector could not reach the server"]);
    }

    // A host name in the domain that never resolves: the same 1042 as a port where nothing listens.
    [Fact]
    public async Task OpenAsync_HostThatDoesNotResolve_IsSqlsrc224WithNoPartOfTheValue()
    {
        var connection = new MySqlConnectionStringBuilder(server.ConnectionString) { Server = "sqlsrc-nope.invalid" };

        var failure = await ShouldNotOpenAsync(connection);

        failure.ServerLines.ShouldBe(["Error 1042: MySqlConnector could not reach the server"]);
    }

    // SslMode=VerifyFull against the image's own certificate, which no authority signed: MySqlConnector's 1042, with an
    // AuthenticationException inside where the server offers TLS, which takes the certificate's text, and with none
    // where it offers none, as MariaDB 10.11's image, which takes the text of its number.  Whether the server offers
    // TLS is read from the server.  MySqlConnector checks the certificate once the login has passed, and from MariaDB
    // 11.4 trusts the server's own certificate by the password, so the user has no password, and the value names no
    // database, on which the user has no grant.
    [Fact]
    public async Task OpenAsync_CertificateThatVerifyFullRefuses_IsSqlsrc224WithNoPartOfTheValue()
    {
        var offered = await OffersTlsAsync();
        var user = $"sqlsrc_tls_{Guid.NewGuid():N}"[..32];
        await server.ExecuteAsync($"CREATE USER '{user}'@'%'");
        try
        {
            var connection = new MySqlConnectionStringBuilder(server.ConnectionString)
            {
                UserID = user,
                Password = "",
                Database = "",
                SslMode = MySqlSslMode.VerifyFull,
            };

            var failure = await ShouldNotOpenAsync(connection);

            failure
                .ServerLines.ShouldHaveSingleItem()
                .ShouldBe(
                    "Error 1042: " + (offered ? ConnectionTexts.CertificateRefused : ConnectionErrors.UnreachablePrefix)
                );
        }
        finally
        {
            await server.ExecuteAsync($"DROP USER '{user}'@'%'");
        }
    }

    // Whether the server offers TLS, as the cipher of a connection that asks for TLS where it is offered, which is
    // MySqlConnector's default, says: the cipher is empty on a server with none.  MySQL 8.4 has no have_ssl variable,
    // so the status that both engines have is read.
    private async Task<bool> OffersTlsAsync()
    {
        await using var connection = new MySqlConnection(server.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'", connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        return await reader.ReadAsync(TestContext.Current.CancellationToken) && reader.GetString(1).Length > 0;
    }

    // A server's error once the call's token is cancelled is the cancellation, never the call's answer: the call
    // cancels the token, then runs under the test's own a statement that the server refuses.
    [Fact]
    public async Task AnswerAsync_ServerErrorOnceTheTokenIsCancelled_ThrowsOperationCanceledWithTheToken()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        List<MySqlException> thrown = [];

        var answered = AnswerRefusedAsync(session, cancel.CancelAsync, thrown, cancel.Token);

        var cancelled = await Should.ThrowAsync<OperationCanceledException>(answered);
        cancelled.CancellationToken.ShouldBe(cancel.Token);
        thrown.ShouldHaveSingleItem().ErrorCode.ShouldBe(MySqlErrorCode.NoSuchTable);
    }

    // The same error with the token not cancelled is the call's answer, through the error function it is given.
    [Fact]
    public async Task AnswerAsync_ServerErrorWithTheTokenNotCancelled_IsTheFailedAnswer()
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        List<MySqlException> thrown = [];

        var answer = await AnswerRefusedAsync(session, static () => Task.CompletedTask, thrown, cancel.Token);

        answer.ShouldBe(new MySqlFamilyServerError(1146, "42S02", ConnectionTexts.SessionRefused));
        thrown.ShouldHaveSingleItem().ErrorCode.ShouldBe(MySqlErrorCode.NoSuchTable);
    }

    // A run that is cancelled while it opens a session ends as a cancellation, never as an answer of "open", and the
    // exchange is given the run's own token.
    [Fact]
    public async Task OpenAsync_TokenCancelled_ThrowsOperationCanceled()
    {
        List<CancellationToken> tokens = [];
        var exchange = new HookedExchange(
            before: (_, _, token) =>
            {
                tokens.Add(token);
                return Task.CompletedTask;
            }
        );
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancel.CancelAsync();

        _ = await Should.ThrowAsync<OperationCanceledException>(
            Sessions.OpenAsync(server.ConnectionString, exchange, cancellationToken: cancel.Token)
        );

        tokens.ShouldBe([cancel.Token]);
    }

    // No session, SQLSRC224 at no step for the database, and nothing of the value in any text of the failure or in the
    // capture: not the whole value, the password, the host, the user, or the database's name when it is not the
    // logical name, which the run prints whatever the describer does and which the container's database shares.  The
    // capture is searched without its engine, which the module's user and password are named after.
    private static async Task<DescribeFailure> ShouldNotOpenAsync(MySqlConnectionStringBuilder connection)
    {
        var (opened, capture) = await Sessions.OpenCapturedAsync(connection.ConnectionString);
        var calls = CaptureJson
            .Write(capture)
            .Replace($"\"engine\": \"{capture.Engine}\"", string.Empty, StringComparison.Ordinal);

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC224");
        failure.Arguments.ShouldBe([FamilyDatabases.Database]);
        failure.Step.ShouldBeNull();
        string[] words =
        [
            connection.ConnectionString,
            connection.Password,
            connection.Server,
            connection.UserID,
            connection.Database == FamilyDatabases.Database ? string.Empty : connection.Database,
        ];
        foreach (var word in words.Where(static word => word.Length > 0))
        {
            Failures.TextsOf(failure).ShouldAllBe(text => !text.Contains(word, StringComparison.Ordinal));
            calls.ShouldNotContain(word, Case.Sensitive);
        }

        return failure;
    }

    // AnswerAsync of a call that runs "before", then a statement of the session's own on a table that does not exist,
    // 1146, under the test's token, so that the server refuses it whether the call's token is cancelled or not; each
    // MySqlException it throws goes in "thrown".  The call's error is AtOpen's, and its failed answer the error.
    private static Task<MySqlFamilyServerError?> AnswerRefusedAsync(
        MySqlFamilySession session,
        Func<Task> before,
        List<MySqlException> thrown,
        CancellationToken token
    ) =>
        MySqlFamilyLive.AnswerAsync<MySqlFamilyServerError?>(
            async () =>
            {
                await before();
                var own = TestContext.Current.CancellationToken;
                await using var command = await session.Connection.OwnCommandAsync(
                    "SELECT 1 FROM sqlsrc_nope",
                    [],
                    own
                );
                try
                {
                    await using var reader = await command.ExecuteReaderAsync(own);
                }
                catch (MySqlException exception)
                {
                    thrown.Add(exception);
                    throw;
                }

                return null;
            },
            ConnectionErrors.AtOpen,
            static error => error,
            token
        );

    // The first row of a statement of the test's own, on a plain connection of the container's database, each value
    // as text.
    private async Task<IReadOnlyList<string>> ReadAsync(string sql)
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

    // A port of the loopback that a listener held and let go, so that nothing listens on it.
    private static uint FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return (uint)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    // The informational version of the MySqlConnector that the test has loaded, without the commit after the "+".
    private static string LoadedMySqlConnectorVersion() =>
        typeof(MySqlConnection)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            .ShouldNotBeNull()
            .InformationalVersion.Split('+')[0];
}
