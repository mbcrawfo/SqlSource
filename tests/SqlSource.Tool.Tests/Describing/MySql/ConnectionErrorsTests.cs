using Shouldly;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The describer's own errors, the text that an error at "open" gets by its number, and how an error is printed as a
// server line.  MySqlException has no public constructor, so what AtOpen makes of one is tested against the
// containers.
public sealed class ConnectionErrorsTests
{
    // The numbers are the findings', the same on all six images: access denied, unknown database and a server that
    // could not be reached.  Any other number is a session the server refused, such as 1044, a database the user may
    // not open.
    [Theory]
    [InlineData(1045, "the server refused the login")]
    [InlineData(1049, "the server has no such database")]
    [InlineData(1042, "MySqlConnector could not reach the server")]
    [InlineData(1044, "the server refused to open a session")]
    [InlineData(0, "the server refused to open a session")]
    public void TextAtOpen_Number_IsItsFixedText(int number, string text) =>
        ConnectionErrors.TextAtOpen(number).ShouldBe(text);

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
