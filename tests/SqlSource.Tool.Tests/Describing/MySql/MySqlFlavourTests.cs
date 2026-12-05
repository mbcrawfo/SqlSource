using System;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The flavour of each engine of the family, and how a server is recognised by the version it reports.  The versions
// are VERSION() on each image of the findings, and the version of MariaDB 10.11's handshake, which starts with 5.5.5-.
public sealed class MySqlFlavourTests
{
    [Fact]
    public void Of_MySql_IsMySqlsFlavour()
    {
        var flavour = MySqlFlavour.Of(SqlDialect.MySql);

        flavour.ShouldBeSameAs(MySqlFlavour.MySql);
        flavour.Dialect.ShouldBe(SqlDialect.MySql);
        flavour.EngineName.ShouldBe("MySQL");
        flavour.Floor.ToString().ShouldBe("8.4");
        flavour.VersionMark.ShouldBeNull();
    }

    [Fact]
    public void Of_MariaDb_IsMariaDbsFlavour()
    {
        var flavour = MySqlFlavour.Of(SqlDialect.MariaDb);

        flavour.ShouldBeSameAs(MySqlFlavour.MariaDb);
        flavour.Dialect.ShouldBe(SqlDialect.MariaDb);
        flavour.EngineName.ShouldBe("MariaDB");
        flavour.Floor.ToString().ShouldBe("10.11");
        flavour.VersionMark.ShouldBe("MariaDB");
    }

    // SqlDialect is internal, so a public theory cannot take it as its row.
    [Fact]
    public void Of_AnotherDialect_Throws()
    {
        foreach (var dialect in (SqlDialect[])[SqlDialect.Ansi, SqlDialect.PostgreSql, SqlDialect.SqlServer])
        {
            Should
                .Throw<ArgumentOutOfRangeException>(() => MySqlFlavour.Of(dialect), dialect.ToString())
                .ParamName.ShouldBe("dialect");
        }
    }

    [Theory]
    [InlineData("8.4.13")]
    [InlineData("9.7.4")]
    [InlineData("8.0.36-proxy")]
    public void OfServer_VersionWithoutTheMark_IsMySql(string version) =>
        MySqlFlavour.OfServer(version).ShouldBeSameAs(MySqlFlavour.MySql);

    [Theory]
    [InlineData("10.11.20-MariaDB-ubu2204")]
    [InlineData("11.4.14-MariaDB-ubu2404")]
    [InlineData("11.8.10-MariaDB-ubu2404")]
    [InlineData("12.3.4-MariaDB-ubu2404")]
    [InlineData("5.5.5-10.11.20-MariaDB-ubu2204")]
    [InlineData("10.6.18-mariadb")]
    public void OfServer_VersionWithTheMark_IsMariaDb(string version) =>
        MySqlFlavour.OfServer(version).ShouldBeSameAs(MySqlFlavour.MariaDb);
}
