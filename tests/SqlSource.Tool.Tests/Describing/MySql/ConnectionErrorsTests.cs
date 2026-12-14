using Shouldly;
using SqlSource.Snapshot;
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

    // After open: 1205 is the session's lock_wait_timeout ending a wait on a lock, each privilege the server checks at
    // prepare, 1045, which a view whose definer is gone gives, and every number whose message names the account and
    // the client's address, so each has a fixed text on both engines.
    [Theory]
    [InlineData(1205, "the server did not answer in time")]
    [InlineData(1142, "the account lacks a privilege on a table the query names")]
    [InlineData(1143, "the account lacks a privilege on a column the query names")]
    [InlineData(1044, "the account lacks a privilege on a database the query names")]
    [InlineData(1370, "the account lacks a privilege on a routine the query names")]
    [InlineData(1045, "the account is refused an object the query names")]
    [InlineData(1449, "the definer of a view or routine the query names does not exist")]
    [InlineData(1080, "the server gave an error whose message names the account")]
    [InlineData(1129, "the server gave an error whose message names the account")]
    [InlineData(1130, "the server gave an error whose message names the account")]
    [InlineData(1141, "the server gave an error whose message names the account")]
    [InlineData(1147, "the server gave an error whose message names the account")]
    [InlineData(1152, "the server gave an error whose message names the account")]
    [InlineData(1184, "the server gave an error whose message names the account")]
    [InlineData(1203, "the server gave an error whose message names the account")]
    [InlineData(1226, "the server gave an error whose message names the account")]
    [InlineData(1396, "the server gave an error whose message names the account")]
    [InlineData(1403, "the server gave an error whose message names the account")]
    [InlineData(1211, "the server gave an error whose message names the account")]
    [InlineData(1448, "the server gave an error whose message names the account")]
    [InlineData(1698, "the server gave an error whose message names the account")]
    [InlineData(1873, "the server gave an error whose message names the account")]
    public void TextOf_SharedNumberOnAnOpenConnection_IsItsFixedTextOnBothEngines(int number, string text)
    {
        foreach (var flavour in new[] { MySqlFlavour.MySql, MySqlFlavour.MariaDb })
        {
            ConnectionErrors.TextOf(number, "denied to user 'u'@'192.168.1.1'", open: true, flavour).ShouldBe(text);
        }
    }

    // A number of one engine alone has its row's text on its engine, and the server's message on the other, whose
    // server gives the number another meaning or none.
    [Theory]
    [InlineData(SidecarValues.Engine.MySql, 3024, "the server did not answer in time")]
    [InlineData(SidecarValues.Engine.MySql, 3118, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3211, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3212, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3639, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3878, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3894, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3895, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3914, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3955, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 4060, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 4064, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 4102, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 6126, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 6127, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3162, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3163, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3232, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3523, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3524, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3530, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3531, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3628, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3638, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3879, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3880, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3897, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3925, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3926, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3928, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 3946, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 4005, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 4006, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MySql, 4027, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 1969, "the server did not answer in time")]
    [InlineData(
        SidecarValues.Engine.MariaDb,
        1446,
        "the definer of a view or routine the query names does not exist, or is not valid"
    )]
    [InlineData(SidecarValues.Engine.MariaDb, 1275, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 1973, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 1974, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 1700, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 1959, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 1961, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 1962, "the server gave an error whose message names the account")]
    [InlineData(SidecarValues.Engine.MariaDb, 4227, "the server gave an error whose message names the account")]
    public void TextOf_NumberOfOneEngine_IsItsRowOnThatEngineAndTheMessageOnTheOther(
        string engine,
        int number,
        string text
    )
    {
        var own = MySqlFamilyScript.FlavourOf(engine);
        var other = own == MySqlFlavour.MySql ? MySqlFlavour.MariaDb : MySqlFlavour.MySql;

        ConnectionErrors.TextOf(number, "the message", open: true, own).ShouldBe(text);
        ConnectionErrors.TextOf(number, "the message", open: true, other).ShouldBe("the message");
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public void TextOf_NumberNoRowHolds_IsTheMessage(string engine) =>
        ConnectionErrors
            .TextOf(1064, "You have an error", open: true, MySqlFamilyScript.FlavourOf(engine))
            .ShouldBe("You have an error");

    // A connection that is no longer open has no rows to read: the number is the server's, and it names the session.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public void TextOf_ConnectionNoLongerOpen_IsTheLostConnectionWhateverTheNumber(string engine)
    {
        var flavour = MySqlFamilyScript.FlavourOf(engine);

        ConnectionErrors.TextOf(1205, "m", open: false, flavour).ShouldBe(ConnectionTexts.LostConnection);
        ConnectionErrors.TextOf(1064, "m", open: false, flavour).ShouldBe(ConnectionTexts.LostConnection);
    }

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
