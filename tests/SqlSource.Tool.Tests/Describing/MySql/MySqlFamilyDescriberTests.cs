using System;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The describer of MySQL's family where no server is needed: the dialect of each, its decisions, the parts of a
// connection's value that it hands to the run from the connection, and a value it refuses with its own line.
public sealed class MySqlFamilyDescriberTests
{
    [Fact]
    public void Dialect_OfTheMySqlDescriber_IsMySql() =>
        new MySqlFamilyDescriber(SqlDialect.MySql).Dialect.ShouldBe(SqlDialect.MySql);

    [Fact]
    public void Dialect_OfTheMariaDbDescriber_IsMariaDb() =>
        new MySqlFamilyDescriber(SqlDialect.MariaDb).Dialect.ShouldBe(SqlDialect.MariaDb);

    // SqlDialect is internal, so a public theory cannot take it as its row.
    [Fact]
    public void Constructor_AnotherDialect_Throws()
    {
        foreach (var dialect in (SqlDialect[])[SqlDialect.Ansi, SqlDialect.PostgreSql, SqlDialect.SqlServer])
        {
            Should
                .Throw<ArgumentOutOfRangeException>(() => new MySqlFamilyDescriber(dialect), dialect.ToString())
                .ParamName.ShouldBe("dialect");
        }
    }

    // The describer's decisions are the one list of the family's events, so that replay prints what the list names.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public void DecisionEvents_OfTheDescriber_IsTheEventsList(string engine) =>
        new MySqlFamilyDescriber(MySqlFamilyScript.FlavourOf(engine).Dialect).DecisionEvents.ShouldBeSameAs(
            MySqlFamilyEvents.Decisions
        );

    // MySqlConnector reads no password from the environment, so no variable is a secret of the value.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public void SecretsOf_PasswordVariablesSet_GivesOnlyTheValuesPasswords(string engine) =>
        new MySqlFamilyDescriber(MySqlFamilyScript.FlavourOf(engine).Dialect)
            .SecretsOf("Server=h;Password=Sesame123;Certificate Password=Opensez9", static _ => "envpass1")
            .ShouldBe(["Sesame123", "Opensez9"]);

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public void RewriteOf_ValueThatIgnoresPrepare_IsTheConnectionsTextWithItForced(string engine) =>
        new MySqlFamilyDescriber(MySqlFamilyScript.FlavourOf(engine).Dialect)
            .RewriteOf("Server=h;IgnorePrepare=true;pwd=secret")
            .ShouldBe("Server=h;Password=secret;Ignore Prepare=False");

    // The value is refused before anything is opened, with the describer's own line and nothing of MySqlConnector's
    // text, which quotes a keyword it does not know; the capture of the call holds nothing of it either.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task OpenAsync_ValueTheBuilderCannotRead_IsSqlsrc224WithTheFixedLine(string engine)
    {
        var capture = new DescribeCapture(engine);

        var opened = await new MySqlFamilyDescriber(MySqlFamilyScript.FlavourOf(engine).Dialect).OpenAsync(
            "app",
            "Server=127.0.0.1;Port=1;Password=" + Secrets.Marker + ";" + Secrets.Marker + "=1",
            new CapturingExchange(LiveExchange.Instance, capture)
        );

        opened.Value.ShouldBeNull();
        var failure = opened.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC224");
        failure.Arguments.ShouldBe(["app"]);
        failure.ServerLines.ShouldBe(["MySqlConnector cannot read the connection string"]);
        Failures.TextsOf(failure).ShouldAllBe(text => !text.Contains(Secrets.Marker, StringComparison.Ordinal));
        CaptureJson.Write(capture).ShouldNotContain(Secrets.Marker);
        capture.Calls.ShouldHaveSingleItem().Method.ShouldBe("open");
    }
}
