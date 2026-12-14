using System;
using System.Linq;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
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

    // The numbers of the engine's own rows, and not the ones that ConnectionErrors reads on both.
    [Theory]
    [InlineData(SidecarValues.Engine.MySql, 3024)]
    [InlineData(SidecarValues.Engine.MySql, 3118)]
    [InlineData(SidecarValues.Engine.MySql, 6127)]
    [InlineData(SidecarValues.Engine.MySql, 3530)]
    [InlineData(SidecarValues.Engine.MariaDb, 1969)]
    [InlineData(SidecarValues.Engine.MariaDb, 1446)]
    [InlineData(SidecarValues.Engine.MariaDb, 1275)]
    [InlineData(SidecarValues.Engine.MariaDb, 1974)]
    [InlineData(SidecarValues.Engine.MariaDb, 1959)]
    public void ServerErrorOf_NumberOfTheEngine_IsItsRowAndNullOnTheOther(string engine, int number)
    {
        var own = MySqlFamilyScript.FlavourOf(engine);
        var other = own == MySqlFlavour.MySql ? MySqlFlavour.MariaDb : MySqlFlavour.MySql;

        own.ServerErrorOf(number).ShouldNotBeNull().Number.ShouldBe(number);
        other.ServerErrorOf(number).ShouldBeNull();
    }

    [Fact]
    public void ServerErrorOf_RowsOfTheEngines_AreTheTable()
    {
        MySqlFlavour
            .MySql.ServerErrors.Select(row => row.Number)
            .ShouldBe([
                3024,
                3118,
                3162,
                3163,
                3211,
                3212,
                3232,
                3523,
                3524,
                3530,
                3531,
                3628,
                3638,
                3639,
                3878,
                3879,
                3880,
                3894,
                3895,
                3897,
                3914,
                3925,
                3926,
                3928,
                3946,
                3955,
                4005,
                4006,
                4027,
                4060,
                4064,
                4102,
                6126,
                6127,
            ]);
        MySqlFlavour
            .MariaDb.ServerErrors.Select(row => row.Number)
            .ShouldBe([1969, 1446, 1275, 1700, 1959, 1961, 1962, 1973, 1974, 4227]);
        MySqlFlavour
            .MySql.ServerErrorOf(3024)!
            .Help.ShouldBe(
                "the server's max_execution_time stopped a query of the describer's own: raise it, or set it to 0, "
                    + "which sets no limit, and describe again"
            );
        MySqlFlavour
            .MariaDb.ServerErrorOf(1969)!
            .Help.ShouldBe(
                "the server's max_statement_time stopped a query of the describer's own: raise it, or set it to 0, "
                    + "which sets no limit, and describe again"
            );
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public void ServerErrors_Engine_RepeatNoNumberNorHoldASharedOne(string engine)
    {
        // The numbers that ConnectionErrors.TextOf reads on both engines, before it asks the flavour.
        int[] shared =
        [
            1205,
            1142,
            1143,
            1044,
            1370,
            1045,
            1449,
            1080,
            1129,
            1130,
            1141,
            1147,
            1152,
            1184,
            1203,
            1211,
            1226,
            1396,
            1403,
            1448,
            1698,
            1873,
        ];
        var numbers = MySqlFamilyScript.FlavourOf(engine).ServerErrors.Select(row => row.Number).ToList();

        numbers.ShouldBeUnique();
        numbers.ShouldNotContain(number => shared.Contains(number));
    }
}
