using System;
using System.Linq;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Parsing;

public sealed class SqlDescribableDialectsTests
{
    private static readonly UnreleasedEngines On = new(true);

    // SQLSRC209 names these two in its message.
    [Fact]
    public void All_Off_IsPostgresAndSqlServer() =>
        SqlDescribableDialects
            .All(UnreleasedEngines.Off)
            .Select(SqlDialectName.Canonical)
            .ShouldBe(["postgres", "mssql"]);

    [Fact]
    public void All_On_IsTheFourInTheEnumsOrder() =>
        SqlDescribableDialects
            .All(On)
            .Select(SqlDialectName.Canonical)
            .ShouldBe(["postgres", "mssql", "mysql", "mariadb"]);

    // All is built from the enum, so a new engine is describable once its dialect has an arm of DialectOf, and the
    // engine of each dialect of All is that engine, in the enum's order: every engine on, and the released ones off.
    [Fact]
    public void All_EnginesOfItsDialectsOn_AreTheEnumInOrder() =>
        SqlDescribableDialects
            .All(On)
            .Select(dialect => SqlDescribableDialects.EngineOf(dialect, On))
            .ShouldBe(DatabaseEngines.All);

    [Fact]
    public void All_EnginesOfItsDialectsOff_AreTheReleasedEnginesInOrder() =>
        SqlDescribableDialects
            .All(UnreleasedEngines.Off)
            .Select(dialect => SqlDescribableDialects.EngineOf(dialect, UnreleasedEngines.Off))
            .ShouldBe(DatabaseEngines.All.Where(engine => !UnreleasedEngines.Holds(engine)));

    [Fact]
    public void Contains_EveryDialect_IsTrueForTheTwoOffAndTheFourOn()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            SqlDescribableDialects
                .Contains(dialect, UnreleasedEngines.Off)
                .ShouldBe(dialect is SqlDialect.PostgreSql or SqlDialect.SqlServer, dialect.ToString());
            SqlDescribableDialects
                .Contains(dialect, On)
                .ShouldBe(
                    dialect is SqlDialect.PostgreSql or SqlDialect.SqlServer or SqlDialect.MySql or SqlDialect.MariaDb,
                    dialect.ToString()
                );
        }
    }

    // A dialect that becomes describable needs an engine of its own, or its type override is read by another's rules.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EngineOf_DescribableDialects_EachHasAnEngineOfItsOwn(bool on)
    {
        var unreleased = new UnreleasedEngines(on);

        SqlDescribableDialects
            .All(unreleased)
            .Select(dialect => SqlDescribableDialects.EngineOf(dialect, unreleased))
            .Distinct()
            .Count()
            .ShouldBe(SqlDescribableDialects.All(unreleased).Length);
    }

    // Off is today's: a mysql or mariadb file's type override is read by PostgreSQL's rules.
    [Fact]
    public void EngineOf_EveryDialectOff_IsSqlServerForMssqlAndPostgresOtherwise()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            SqlDescribableDialects
                .EngineOf(dialect, UnreleasedEngines.Off)
                .ShouldBe(
                    dialect == SqlDialect.SqlServer ? DatabaseEngine.SqlServer : DatabaseEngine.PostgreSql,
                    dialect.ToString()
                );
        }
    }

    [Fact]
    public void EngineOf_EveryDialectOn_IsItsOwnEngineOrPostgres()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            SqlDescribableDialects
                .EngineOf(dialect, On)
                .ShouldBe(
                    dialect switch
                    {
                        SqlDialect.SqlServer => DatabaseEngine.SqlServer,
                        SqlDialect.MySql => DatabaseEngine.MySql,
                        SqlDialect.MariaDb => DatabaseEngine.MariaDb,
                        SqlDialect.PostgreSql
                        or SqlDialect.Ansi
                        or SqlDialect.Sqlite
                        or SqlDialect.Oracle
                        or SqlDialect.CockroachDb => DatabaseEngine.PostgreSql,
                        _ => throw new InvalidOperationException(dialect.ToString()),
                    },
                    dialect.ToString()
                );
        }
    }

    // 0-2's round trip: each engine's dialect is described by that engine, on, and off for the released engines.
    [Fact]
    public void DialectOf_EachEngine_IsTheDescribableDialectOfThatEngine()
    {
        foreach (var engine in DatabaseEngines.All)
        {
            var dialect = SqlDescribableDialects.DialectOf(engine);

            SqlDescribableDialects.Contains(dialect, On).ShouldBeTrue(engine.ToString());
            SqlDescribableDialects
                .Contains(dialect, UnreleasedEngines.Off)
                .ShouldBe(!UnreleasedEngines.Holds(engine), engine.ToString());
            SqlDescribableDialects.OwnEngineOf(dialect).ShouldBe(engine);
        }
    }

    [Fact]
    public void DescribingEngineOf_EveryDialectEitherSwitch_IsItsOwnEngineWhenContained()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            foreach (var unreleased in new[] { UnreleasedEngines.Off, On })
            {
                SqlDescribableDialects
                    .DescribingEngineOf(dialect, unreleased)
                    .ShouldBe(
                        SqlDescribableDialects.Contains(dialect, unreleased)
                            ? SqlDescribableDialects.OwnEngineOf(dialect)
                            : null,
                        dialect.ToString()
                    );
            }
        }
    }

    // The switch changes nothing for a dialect of a released engine, or of no engine.
    [Fact]
    public void EachMember_EitherSwitch_AgreesForEveryDialectButTheHeldOnes()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            if (dialect is SqlDialect.MySql or SqlDialect.MariaDb)
            {
                continue;
            }

            var off = UnreleasedEngines.Off;
            SqlDescribableDialects.Contains(dialect, On).ShouldBe(SqlDescribableDialects.Contains(dialect, off));
            SqlDescribableDialects.EngineOf(dialect, On).ShouldBe(SqlDescribableDialects.EngineOf(dialect, off));
            SqlDescribableDialects
                .DescribingEngineOf(dialect, On)
                .ShouldBe(SqlDescribableDialects.DescribingEngineOf(dialect, off));
        }
    }

    [Fact]
    public void OwnEngineOf_EveryDialect_IsTheInverseOfDialectOfAndNullOtherwise()
    {
        foreach (var engine in DatabaseEngines.All)
        {
            SqlDescribableDialects.OwnEngineOf(SqlDescribableDialects.DialectOf(engine)).ShouldBe(engine);
        }

        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            if (
                dialect is not (SqlDialect.PostgreSql or SqlDialect.SqlServer or SqlDialect.MySql or SqlDialect.MariaDb)
            )
            {
                SqlDescribableDialects.OwnEngineOf(dialect).ShouldBeNull(dialect.ToString());
            }
        }
    }

    [Fact]
    public void GateOf_EveryDialect_IsOnForTheHeldEnginesAlone()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            SqlDescribableDialects
                .GateOf(dialect)
                .ShouldBe(new UnreleasedEngines(dialect is SqlDialect.MySql or SqlDialect.MariaDb), dialect.ToString());
        }
    }
}
