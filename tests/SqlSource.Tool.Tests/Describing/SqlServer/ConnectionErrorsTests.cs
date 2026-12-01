using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Testing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.SqlServer;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.SqlServer;

// The describer's own errors, and how every error is printed as a server line.  SqlException has no public
// constructor, so what AtOpen and Of make of one is tested against the container, and of a server that cannot be
// reached, which needs no container, here and in SecretTests.
public sealed class ConnectionErrorsTests
{
    private const string NotOpened = "The describer made no connection to the server of the test.";

    [Fact]
    public void Own_Text_IsOneRowOfNumberClassAndStateZero() =>
        ConnectionErrors
            .Own(ConnectionErrors.UnreadableConnectionString)
            .Errors.ShouldBe([new SqlServerErrorRow(0, 0, 0, "SqlClient cannot read the connection string")]);

    [Fact]
    public void ServerLines_ServerErrors_AreEachMsgLevelAndStateInOrder() =>
        SqlServerErrors
            .ServerLines(
                new SqlServerServerError([
                    new SqlServerErrorRow(4060, 11, 1, "the server cannot open the database for the login"),
                    new SqlServerErrorRow(18456, 14, 1, "the server refused the login"),
                ])
            )
            .ShouldBe([
                "Msg 4060, Level 11, State 1: the server cannot open the database for the login",
                "Msg 18456, Level 14, State 1: the server refused the login",
            ]);

    // SqlClient's native network layer, which it uses on Windows, puts a Win32 code where the managed layer of Linux
    // and macOS puts a SocketException or an AuthenticationException, and each gets the text the managed layer's gets.
    [Theory]
    [InlineData(258, 258, "the connection to the server timed out")]
    [InlineData(11001, 11001, "SqlClient could not reach the server: HostNotFound")]
    [InlineData(10061, 10061, "SqlClient could not reach the server: ConnectionRefused")]
    [InlineData(1225, 1225, "SqlClient could not reach the server: ConnectionRefused")]
    [InlineData(1231, 1231, "SqlClient could not reach the server: NetworkUnreachable")]
    [InlineData(1232, 1232, "SqlClient could not reach the server: HostUnreachable")]
    [InlineData(-2146893019, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146893048, -2146893048, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146893007, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146893017, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146762486, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146762478, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146762482, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146885616, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    [InlineData(-2146885613, null, "the server's certificate is not trusted, or the TLS handshake failed")]
    public void NativeLayerText_NativeError_IsTheTextLinuxGives(int number, int? win32, string text) =>
        ConnectionErrors.NativeLayerText(number, win32).ShouldBe(text);

    // The codes of a server that was not reached, -1, 2, 53 and 64, name no reason, and 64 and 233 can be those of a
    // session that was lost, so none decides a text by itself.  The last is a code of Winsock that has no SocketError.
    [Theory]
    [InlineData(18456, null)]
    [InlineData(4060, null)]
    [InlineData(0, 5)]
    [InlineData(-1, null)]
    [InlineData(2, 2)]
    [InlineData(53, 53)]
    [InlineData(64, 64)]
    [InlineData(233, 233)]
    [InlineData(10102, 10102)]
    public void NativeLayerText_OtherError_IsNull(int number, int? win32) =>
        ConnectionErrors.NativeLayerText(number, win32).ShouldBeNull();

    [Fact]
    public void UnnamedText_NoConnectionMade_IsTheUnreachableTextWithNoReason() =>
        ConnectionErrors.UnnamedText(Guid.Empty).ShouldBe("SqlClient could not reach the server");

    [Fact]
    public void UnnamedText_ConnectionMade_IsTheRefusedSession() =>
        ConnectionErrors
            .UnnamedText(new Guid("5f3a7d3c-1f0e-4a55-9d0b-0c6f5a0a7c11"))
            .ShouldBe("the server refused to open a session");

    // A real open that makes no connection and for which SqlClient gives no reason.  On Windows a pipe that is not
    // there is ERROR_FILE_NOT_FOUND, a port of 0 ERROR_INVALID_PARAMETER, and the address 0.0.0.0
    // ERROR_INVALID_NETNAME.  The managed layer of Linux and macOS cannot use these servers either, and gives no
    // socket's error for them and the number 0, which prints none.
    [Theory]
    [InlineData(@"np:\\.\pipe\sqlsource-no-such-pipe", 2)]
    [InlineData("tcp:127.0.0.1,0", 87)]
    [InlineData("0.0.0.0,1433", 1214)]
    public async Task OpenAsync_NoConnectionMade_IsTheUnreachableText(string server, int number)
    {
        var expected = OperatingSystem.IsWindows() ? Unreached(number) : "SqlClient could not reach the server";

        var line = await ServerLineAsync(server);

        line.ShouldBe(expected);
    }

    // The same for servers that only Windows has, or whose text the managed layer takes from a SocketException.  A
    // named instance that no SQL Server Browser answers for has no code of Windows, shared memory that is not there is
    // ERROR_FILE_NOT_FOUND, and an address of the reserved range ERROR_NETWORK_UNREACHABLE, which names its reason.
    // None asks a name server, whose answer the network decides.
    [Theory]
    [InlineData(@"127.0.0.1\sqlsource-no-such", -1, "")]
    [InlineData(@"lpc:localhost\sqlsource-no-such", 2, "")]
    [InlineData("240.0.0.1,1433", 1231, ": NetworkUnreachable")]
    public async Task OpenAsync_NoConnectionMadeOnWindows_IsTheUnreachableText(string server, int number, string reason)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "SqlClient uses its native network layer on Windows alone.");

        var line = await ServerLineAsync(server);

        line.ShouldBe(Unreached(number) + reason);
    }

    // A real open of a server that accepts the connection and closes it unanswered: a session that was lost, and not a
    // server that was not reached for a reason SqlClient does not give.  On Linux SqlClient gives nothing to tell it
    // by, and on Windows the socket's error, as macOS may.
    [Fact]
    public async Task OpenAsync_ConnectionClosedByTheServer_IsNotTheUnreachableTextWithNoReason()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var opening = ServerLineAsync(
            string.Create(CultureInfo.InvariantCulture, $"tcp:127.0.0.1,{port}"),
            timeout: 30
        );

        _ = await Eventually.WithinAsync(CloseOneAsync(listener), NotOpened);
        const string Lost = ": SqlClient could not reach the server: Connection(Reset|Aborted)$";
        const string NoSession = "^the server refused to open a session$";
        (await opening).ShouldMatch(OperatingSystem.IsWindows() ? Lost : $"{Lost}|{NoSession}");
    }

    // The same on Windows for a code that only the connection's id tells from a server that was not reached: a pipe
    // that is closed once it was opened is ERROR_PIPE_NOT_CONNECTED, 233.  SqlClient opens a pipe in message mode
    // alone.
    [Fact]
    public async Task OpenAsync_PipeClosedByTheServer_IsTheRefusedSession()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows has pipes in message mode.");
            return;
        }

        var name = "sqlsource-" + Path.GetRandomFileName();
        await using var pipe = new NamedPipeServerStream(
            name,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Message,
            PipeOptions.Asynchronous
        );

        var opening = ServerLineAsync(@"np:\\.\pipe\" + name, timeout: 30);

        _ = await Eventually.WithinAsync(CloseOneAsync(pipe), NotOpened);
        (await opening).ShouldBe("Msg 233, Level 20, State 0: the server refused to open a session");
    }

    // An error of the describer's own has no number, and its line is the text alone.
    [Fact]
    public void ServerLines_OwnError_IsTheTextAlone() =>
        SqlServerErrors
            .ServerLines(ConnectionErrors.Own(ConnectionTexts.LostConnection))
            .ShouldBe(["the connection to the server was lost"]);

    private static string Unreached(int number) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Msg {number}, Level 20, State 0: SqlClient could not reach the server"
        );

    // The one line of the server's with which a describer's open of the server fails.
    private static async Task<string> ServerLineAsync(string server, int timeout = 1)
    {
        var connection = string.Create(
            CultureInfo.InvariantCulture,
            $"Data Source={server};Connect Timeout={timeout};Encrypt=False;User ID=app;Password={Secrets.Marker}"
        );

        var opened = await new SqlServerDescriber().OpenAsync("app", connection);

        return opened.Failure.ShouldNotBeNull().ServerLines.ShouldHaveSingleItem();
    }

    // Accepts one connection, reads the first of what it sends and closes it.  It returns how many bytes that was.
    private static async Task<int> CloseOneAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        return await client.GetStream().ReadAsync(new byte[4096], TestContext.Current.CancellationToken);
    }

    private static async Task<int> CloseOneAsync(NamedPipeServerStream pipe)
    {
        await pipe.WaitForConnectionAsync(TestContext.Current.CancellationToken);
        var read = await pipe.ReadAsync(new byte[4096], TestContext.Current.CancellationToken);
        pipe.Disconnect();
        return read;
    }
}
