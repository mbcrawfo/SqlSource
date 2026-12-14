using System;
using System.Linq;
using System.Threading.Tasks;
using MySqlConnector;
using Shouldly;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The connection of the family's describer where no server is needed: the parts of a value it gives the run to
// remove, the text the driver is handed, a value it cannot read, and an own command that would send a value unprepared.
// The test of the environment sets a variable of the test process, so the class is in the collection that runs alone.
[Collection(nameof(ChangesTheEnvironment))]
public sealed class MySqlFamilyConnectionTests
{
    // MySqlConnectionStringBuilder's constructor throws an ArgumentException for each: a keyword it does not know, a
    // text that is no list of keywords and values, and a value out of its keyword's range.
    public static TheoryData<string> Unreadable { get; } =
        new("Server=h;Nonsense=1;Password=Sesame123", "=;", "Server=h;Password=Sesame123;Port=99999999999");

    [Theory]
    [InlineData("Server=h;Password=Sesame123")]
    [InlineData("Server=h;pwd=Sesame123")]
    public void SecretsOf_ValueWithAPassword_GivesThePassword(string connection) =>
        MySqlFamilyConnection.SecretsOf(connection).ShouldBe(["Sesame123"]);

    [Theory]
    [InlineData("Server=h;CertificatePassword=Opensez9")]
    [InlineData("Server=h;certificate password=Opensez9")]
    public void SecretsOf_ValueWithACertificatePassword_GivesIt(string connection) =>
        MySqlFamilyConnection.SecretsOf(connection).ShouldBe(["Opensez9"]);

    [Fact]
    public void SecretsOf_ValueWithBoth_GivesBoth() =>
        MySqlFamilyConnection
            .SecretsOf("Server=h;Certificate Password=Opensez9;pwd=Sesame123")
            .ShouldBe(["Sesame123", "Opensez9"]);

    [Theory]
    [InlineData("Server=h;User ID=u")]
    [InlineData("Server=h;Password=;CertificatePassword=")]
    public void SecretsOf_ValueWithNeither_GivesNone(string connection) =>
        MySqlFamilyConnection.SecretsOf(connection).ShouldBeEmpty();

    [Theory]
    [MemberData(nameof(Unreadable))]
    public void SecretsOf_ValueTheBuilderCannotRead_GivesNoneAndDoesNotThrow(string connection) =>
        MySqlFamilyConnection.SecretsOf(connection).ShouldBeEmpty();

    // MySqlConnector reads no password from the environment, so a variable that the mysql client reads is no secret
    // of the value.
    [Fact]
    public void SecretsOf_PasswordVariableSet_GivesOnlyTheValuesPassword()
    {
        const string Variable = "MYSQL_PWD";
        var was = Environment.GetEnvironmentVariable(Variable);
        try
        {
            Environment.SetEnvironmentVariable(Variable, "envpass1");

            MySqlFamilyConnection.SecretsOf("Server=h;Password=Sesame123").ShouldBe(["Sesame123"]);
            MySqlFamilyConnection.SecretsOf("Server=h").ShouldBeEmpty();
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, was);
        }
    }

    [Fact]
    public void RewriteOf_ValueThatIgnoresPrepare_ForcesItOff() =>
        MySqlFamilyConnection
            .RewriteOf("Server=h;IgnorePrepare=true;uid=u;pwd=secret")
            .ShouldBe("Server=h;User ID=u;Password=secret;Ignore Prepare=False");

    // The option's default is false, and forcing it writes it all the same: the text is the one the driver is handed.
    [Fact]
    public void RewriteOf_ValueWithoutTheOption_HoldsItForced() =>
        MySqlFamilyConnection
            .RewriteOf("Server=h;uid=u;pwd=secret")
            .ShouldBe("Server=h;User ID=u;Password=secret;Ignore Prepare=False");

    [Theory]
    [MemberData(nameof(Unreadable))]
    public void RewriteOf_ValueTheBuilderCannotRead_IsNull(string connection) =>
        MySqlFamilyConnection.RewriteOf(connection).ShouldBeNull();

    [Fact]
    public void DriverVersion_OfTheDriver_IsItsVersionWithoutTheCommit() =>
        MySqlFamilyConnection.DriverVersion.ShouldBe("3.0.0");

    [Fact]
    public async Task ToString_OfAConnection_LeavesTheValueOut()
    {
        await using var connection = new MySqlFamilyConnection(Secrets.ConnectionWithMarker, null);

        connection.ToString().ShouldBe("MySqlFamilyConnection");
    }

    // The value is read by the first call that needs the connection, before anything is opened, and the driver's
    // text, which quotes a keyword it does not know and some values, is replaced by the describer's own.
    [Fact]
    public async Task OwnCommandAsync_ValueTheBuilderCannotRead_ThrowsTheFixedText()
    {
        await using var connection = new MySqlFamilyConnection(
            "Server=127.0.0.1;Port=1;" + Secrets.Marker + "=1",
            null
        );

        var exception = await Should.ThrowAsync<MySqlFamilyConnection.UnusableException>(
            connection.OwnCommandAsync("SELECT 1", [], TestContext.Current.CancellationToken)
        );

        exception.Message.ShouldBe("MySqlConnector cannot read the connection string");
        exception.InnerException.ShouldBeNull();
    }

    // Unprepared, the driver would write each value into the text it sends; the command has no connection, so the
    // refusal comes before anything could be sent, whatever the values.
    public static TheoryData<string[]> Values { get; } = new(["x"], ["\\'; DROP TABLE victim; -- "], ["a", "b"]);

    [Theory]
    [MemberData(nameof(Values))]
    public async Task ExecuteReaderAsync_CommandWithValuesNotPrepared_Throws(string[] values)
    {
        await using var command = MySqlFamilyOwnCommand.Unprepared(
            string.Join(", ", values.Select(static (_, index) => "@value" + index).Prepend("SELECT 1")),
            [.. values.Select(static (value, index) => new MySqlParameter("@value" + index, value))]
        );

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            command.ExecuteReaderAsync(TestContext.Current.CancellationToken)
        );

        exception.Message.ShouldBe(
            "The describer's own command holds a value and is not prepared, so the driver would write the value into "
                + "its text."
        );
    }
}
