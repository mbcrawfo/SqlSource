using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Shouldly;
using SqlSource.Tool.Describing.SqlServer;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.SqlServer;

// What the connection makes of an exception of SqlClient's open for a value it read, and which values it refuses
// before it opens.  The refusal of a missing provider of authentication comes only from a server that asks for a
// federated token, which only Azure does, so the exception is built here as SqlClient builds it: an ArgumentException
// with no parameter's name.  SqlClient's refusals of MultiSubnetFailover are built as TdsParser.ProcessSNIError throws
// them, an ArgumentException or an InvalidOperationException; the named pipe's is provoked here and in
// SqlServerDescriberTests, and so is an InvalidOperationException from elsewhere, through a listener on loopback.
public sealed class SqlServerConnectionTests
{
    private const string ProviderMissing = "Cannot find an authentication provider for 'ActiveDirectoryDefault'.";

    private const string NonTcpProtocol =
        "Connecting to a SQL Server instance using the MultiSubnetFailover connection option is only supported "
        + "when using the TCP protocol.";

    private const string NamedInstance =
        "Connecting to a named SQL Server instance using the MultiSubnetFailover connection option is not supported.";

    private const string TooManyAddresses =
        "Connecting with the MultiSubnetFailover connection option to a SQL Server instance configured with more "
        + "than 64 IP addresses is not supported.";

    [Theory]
    [InlineData("Active Directory Default")]
    [InlineData("Active Directory Managed Identity")]
    [InlineData("Active Directory Service Principal")]
    public void OwnTextAtOpen_ArgumentExceptionForAnEntraMethod_IsTheFixedText(string method) =>
        SqlServerConnection
            .OwnTextAtOpen(new ArgumentException(ProviderMissing), Builder("Authentication=" + method))
            .ShouldBe("SqlClient has no provider for the Authentication of the connection string");

    // Any other ArgumentException of open is a bug, and stays one.
    [Theory]
    [InlineData("")]
    [InlineData("Authentication=Sql Password")]
    public void OwnTextAtOpen_ArgumentExceptionWithoutAnEntraMethod_IsNone(string authentication) =>
        SqlServerConnection
            .OwnTextAtOpen(new ArgumentException(ProviderMissing), Builder(authentication))
            .ShouldBeNull();

    [Fact]
    public void OwnTextAtOpen_OtherExceptionForAnEntraMethod_IsNone() =>
        SqlServerConnection
            .OwnTextAtOpen(new InvalidOperationException("a bug"), Builder("Authentication=Active Directory Default"))
            .ShouldBeNull();

    // SqlClient refuses MultiSubnetFailover over anything but TCP as it connects, before the login, so it is the
    // cause even when the value's Authentication needs a provider SqlClient lacks.
    [Theory]
    [InlineData("np:x", "")]
    [InlineData(" NP :x", "")]
    [InlineData("lpc:x", "")]
    [InlineData("admin:x", "")]
    [InlineData("via:x", "")]
    [InlineData(@"\\x\pipe\sql\query", "")]
    [InlineData(@"(LocalDB)\MSSQLLocalDB", "")]
    [InlineData("np:x", "Authentication=Active Directory Default")]
    public void OwnTextAtOpen_ArgumentExceptionForMultiSubnetFailoverOverAnotherProtocol_IsConflictingSettings(
        string dataSource,
        string settings
    ) =>
        SqlServerConnection
            .OwnTextAtOpen(
                new ArgumentException(NonTcpProtocol),
                Builder(dataSource, "MultiSubnetFailover=True;" + settings)
            )
            .ShouldBe("SqlClient does not accept these settings of the connection string together");

    [Theory]
    [InlineData("np:x", "")]
    [InlineData("x", "MultiSubnetFailover=True")]
    [InlineData("tcp:x,1", "MultiSubnetFailover=True")]
    [InlineData(@"x\inst", "")]
    public void OwnTextAtOpen_ArgumentExceptionThatNoSettingExplains_IsNone(string dataSource, string settings) =>
        SqlServerConnection.OwnTextAtOpen(new ArgumentException("a bug"), Builder(dataSource, settings)).ShouldBeNull();

    [Theory]
    [InlineData(@"x\inst")]
    [InlineData(@"tcp:x\inst")]
    public void OwnTextAtOpen_ArgumentExceptionForMultiSubnetFailoverWithANamedInstance_IsTheFixedText(
        string dataSource
    ) =>
        SqlServerConnection
            .OwnTextAtOpen(new ArgumentException(NamedInstance), Builder(dataSource, "MultiSubnetFailover=True"))
            .ShouldBe("SqlClient does not accept MultiSubnetFailover with a named instance");

    // A named instance with MultiSubnetFailover was not refused in a probe, so a missing provider explains it first.
    [Fact]
    public void OwnTextAtOpen_ArgumentExceptionForANamedInstanceAndAnEntraMethod_IsNoProvider() =>
        SqlServerConnection
            .OwnTextAtOpen(
                new ArgumentException(ProviderMissing),
                Builder(@"x\inst", "MultiSubnetFailover=True;Authentication=Active Directory Default")
            )
            .ShouldBe("SqlClient has no provider for the Authentication of the connection string");

    [Theory]
    [InlineData("x")]
    [InlineData("tcp:x,1")]
    public void OwnTextAtOpen_InvalidOperationExceptionOfTheNetworkLayerForMultiSubnetFailoverOverTcp_IsTheFixedText(
        string dataSource
    ) =>
        SqlServerConnection
            .OwnTextAtOpen(
                new InvalidOperationException(TooManyAddresses),
                refusedByTheNetworkLayer: true,
                Builder(dataSource, "MultiSubnetFailover=True")
            )
            .ShouldBe("SqlClient does not accept MultiSubnetFailover for a server with more than 64 addresses");

    [Theory]
    [InlineData("x", "")]
    [InlineData("np:x", "MultiSubnetFailover=True")]
    public void OwnTextAtOpen_InvalidOperationExceptionOfTheNetworkLayerThatNoSettingExplains_IsNone(
        string dataSource,
        string settings
    ) =>
        SqlServerConnection
            .OwnTextAtOpen(
                new InvalidOperationException("a bug"),
                refusedByTheNetworkLayer: true,
                Builder(dataSource, settings)
            )
            .ShouldBeNull();

    // A peer that answers the pre-login with a packet SqlClient cannot read gives the same type from elsewhere.
    [Fact]
    public void OwnTextAtOpen_InvalidOperationExceptionFromElsewhereWithMultiSubnetFailover_IsNone() =>
        SqlServerConnection
            .OwnTextAtOpen(
                new InvalidOperationException("Internal connection fatal error. Error state: 18"),
                refusedByTheNetworkLayer: false,
                Builder("x", "MultiSubnetFailover=True")
            )
            .ShouldBeNull();

    // An exception of a type derived from InvalidOperationException is not the one SqlClient throws for the addresses.
    [Fact]
    public void OwnTextAtOpen_DerivedInvalidOperationExceptionWithMultiSubnetFailover_IsNone() =>
        SqlServerConnection
            .OwnTextAtOpen(
                new ObjectDisposedException("a bug"),
                refusedByTheNetworkLayer: true,
                Builder("x", "MultiSubnetFailover=True")
            )
            .ShouldBeNull();

    // SqlClient refuses np: with MultiSubnetFailover on every platform, before anything is sent, so this holds the
    // name of the method that throws each of its refusals of MultiSubnetFailover.
    [Fact]
    public async Task RefusedByTheNetworkLayer_SqlClientsRefusalOfANamedPipe_IsTrue()
    {
        await using var connection = new SqlConnection("Data Source=np:127.0.0.1;MultiSubnetFailover=True");

        var exception = await Should.ThrowAsync<ArgumentException>(
            connection.OpenAsync(TestContext.Current.CancellationToken)
        );

        SqlServerConnection.RefusedByTheNetworkLayer(exception).ShouldBeTrue();
    }

    // A peer that answers the pre-login with a packet SqlClient cannot read: SqlClient throws an
    // InvalidOperationException, "Internal connection fatal error", which no setting explains, so it stays a bug.
    [Fact]
    public async Task OwnTextAtOpen_SqlClientsExceptionForAnUnreadablePreLogin_IsNone()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var builder = new SqlConnectionStringBuilder(
            $"Data Source=tcp:127.0.0.1,{port};MultiSubnetFailover=True;User ID=u;Password=p;Encrypt=Optional;"
                + "Pooling=false"
        );
        await using var connection = new SqlConnection(builder.ConnectionString);
        var opening = connection.OpenAsync(TestContext.Current.CancellationToken);

        using var peer = await AnswerWithAnUnreadablePreLoginAsync(listener, TestContext.Current.CancellationToken);
        var exception = await Should.ThrowAsync<InvalidOperationException>(opening);

        exception.GetType().ShouldBe(typeof(InvalidOperationException));
        SqlServerConnection.RefusedByTheNetworkLayer(exception).ShouldBeFalse();
        SqlServerConnection.OwnTextAtOpen(exception, builder).ShouldBeNull();
    }

    // Answers the first connection's pre-login with a header of 8 bytes and no options, and gives the connection back
    // open, for the caller to close once SqlClient has read the answer.
    private static async Task<TcpClient> AnswerWithAnUnreadablePreLoginAsync(
        TcpListener listener,
        CancellationToken token
    )
    {
        var client = await listener.AcceptTcpClientAsync(token);
        var stream = client.GetStream();
        _ = await stream.ReadAsync(new byte[4096], token);
        await stream.WriteAsync(new byte[] { 4, 1, 0, 8, 0, 0, 1, 0 }, token);
        return client;
    }

    // Only open throws it, and only for a value SqlClient read, so its type is enough.
    [Theory]
    [InlineData("")]
    [InlineData("Authentication=Active Directory Default")]
    public void OwnTextAtOpen_PlatformNotSupportedException_IsTheFixedText(string authentication) =>
        SqlServerConnection
            .OwnTextAtOpen(
                new PlatformNotSupportedException("LocalDB is not supported on this platform."),
                Builder(authentication)
            )
            .ShouldBe("SqlClient does not support this server on this platform");

    [Theory]
    [InlineData("Authentication=Sql Password")]
    [InlineData("Authentication=Sql Password;User ID=a")]
    [InlineData("Authentication=Sql Password;Password=b")]
    [InlineData("Authentication=Sql Password;User ID= ;Password=b")]
    [InlineData("Authentication=Active Directory Password;User ID=a")]
    [InlineData("Authentication=Active Directory Service Principal;Password=b")]
    public void LacksCredentials_PasswordMethodWithoutAUserOrAPassword_IsTrue(string settings) =>
        SqlServerConnection.LacksCredentials(Builder(settings)).ShouldBeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("User ID=a")]
    [InlineData("Password=b")]
    [InlineData("Authentication=Sql Password;User ID=a;Password=b")]
    [InlineData("Authentication=Active Directory Service Principal;User ID=a;Password=b")]
    [InlineData("Authentication=Active Directory Integrated")]
    [InlineData("Authentication=Active Directory Default")]
    public void LacksCredentials_OtherValue_IsFalse(string settings) =>
        SqlServerConnection.LacksCredentials(Builder(settings)).ShouldBeFalse();

    private static SqlConnectionStringBuilder Builder(string settings) => Builder("x", settings);

    private static SqlConnectionStringBuilder Builder(string dataSource, string settings) =>
        [with("Data Source=" + dataSource + ";" + settings)];
}
