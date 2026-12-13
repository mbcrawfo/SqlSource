using Shouldly;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The describer's own errors, the text that an error at "open" and at a later call gets by its number, and how an error
// is printed as a server line.  MySqlException has no public constructor, so what AtOpen and Of make of one is tested
// against the containers.
public sealed class ConnectionErrorsTests
{
    // The numbers are the findings', the same on all six images: access denied, unknown database and a server that
    // could not be reached.  Any other number is a session the server refused, such as 1044, a database the user may
    // not open.
    [Theory]
    [InlineData(1045, "the server refused the login")]
    [InlineData(1049, "the server has no such database")]
    [InlineData(1042, "MySqlConnector could not reach the server")]
    [InlineData(1044, "the server refused the account the database")]
    [InlineData(0, "the server refused to open a session")]
    public void TextAtOpen_Number_IsItsFixedText(int number, string text) =>
        ConnectionErrors.TextAtOpen(number, handshakeFailed: false).ShouldBe(text);

    // A handshake that failed with an AuthenticationException is the error 1042 of a connection MySqlConnector could
    // not make, and it names the certificate; no other number reads it.
    [Fact]
    public void TextAtOpen_UnreachableAfterAFailedHandshake_IsTheCertificateRefused() =>
        ConnectionErrors.TextAtOpen(1042, handshakeFailed: true).ShouldBe(ConnectionTexts.CertificateRefused);

    [Fact]
    public void TextAtOpen_UnreachableWithoutAFailedHandshake_IsTheUnreachableText() =>
        ConnectionErrors.TextAtOpen(1042, handshakeFailed: false).ShouldBe(ConnectionErrors.UnreachablePrefix);

    [Theory]
    [InlineData(1045, "the server refused the login", true)]
    [InlineData(1045, "the server refused the login", false)]
    [InlineData(1049, "the server has no such database", true)]
    [InlineData(1049, "the server has no such database", false)]
    [InlineData(1044, "the server refused the account the database", true)]
    [InlineData(0, "the server refused to open a session", true)]
    [InlineData(0, "the server refused to open a session", false)]
    public void TextAtOpen_OtherNumber_IgnoresTheHandshake(int number, string text, bool handshakeFailed) =>
        ConnectionErrors.TextAtOpen(number, handshakeFailed).ShouldBe(text);

    // After open: 1205 is the session's lock_wait_timeout ending a wait on a lock, and each privilege the server
    // checks at prepare, and 1045, which a view whose definer is gone gives, has a fixed text, since its message names
    // the account and the client's address.
    [Theory]
    [InlineData(1205, "the server did not answer in time")]
    [InlineData(1142, "the account lacks a privilege on a table the query names")]
    [InlineData(1143, "the account lacks a privilege on a column the query names")]
    [InlineData(1044, "the account lacks a privilege on a database the query names")]
    [InlineData(1370, "the account lacks a privilege on a routine the query names")]
    [InlineData(1045, "the account is refused an object the query names")]
    public void TextOf_NumberOnAnOpenConnection_IsItsFixedText(int number, string text) =>
        ConnectionErrors.TextOf(number, "denied to user 'u'@'192.168.1.1'", open: true).ShouldBe(text);

    // A refusal of the text keeps the server's message: it names what the query names, and no account.
    [Theory]
    [InlineData(1146, "Table 'fixtures.nope' doesn't exist")]
    [InlineData(1064, "You have an error in your SQL syntax")]
    [InlineData(0, "the driver's own message")]
    public void TextOf_OtherNumberOnAnOpenConnection_IsTheMessage(int number, string message) =>
        ConnectionErrors.TextOf(number, message, open: true).ShouldBe(message);

    // A connection that is no longer open is lost, whatever the number says, a lock wait's or a privilege's included.
    [Theory]
    [InlineData(1205)]
    [InlineData(1142)]
    [InlineData(1146)]
    [InlineData(0)]
    public void TextOf_AnyNumberOnAClosedConnection_IsTheLostConnection(int number) =>
        ConnectionErrors
            .TextOf(number, "Connection must be Open", open: false)
            .ShouldBe("the connection to the server was lost");

    [Fact]
    public void Own_Text_IsAnErrorOfNumberZeroWithNoSqlState() =>
        ConnectionErrors
            .Own(ConnectionErrors.UnreadableConnectionString)
            .ShouldBe(new MySqlFamilyServerError(0, null, "MySqlConnector cannot read the connection string"));

    [Fact]
    public void ServerLines_ErrorWithASqlState_IsItsNumberAndSqlState() =>
        MySqlFamilyErrors
            .ServerLines(new MySqlFamilyServerError(1045, "28000", "the server refused the login"))
            .ShouldBe(["Error 1045 (28000): the server refused the login"]);

    // MySqlConnector's 1042 has no SQLSTATE.
    [Fact]
    public void ServerLines_ErrorWithoutASqlState_IsItsNumberAlone() =>
        MySqlFamilyErrors
            .ServerLines(new MySqlFamilyServerError(1042, null, "MySqlConnector could not reach the server"))
            .ShouldBe(["Error 1042: MySqlConnector could not reach the server"]);

    [Fact]
    public void ServerLines_ErrorOfTheDescribersOwn_IsTheTextAlone() =>
        MySqlFamilyErrors
            .ServerLines(ConnectionErrors.Own(ConnectionErrors.UnreadableConnectionString))
            .ShouldBe(["MySqlConnector cannot read the connection string"]);
}
