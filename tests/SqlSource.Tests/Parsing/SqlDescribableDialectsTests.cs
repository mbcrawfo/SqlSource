using System;
using System.Linq;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Parsing;

public sealed class SqlDescribableDialectsTests
{
    // SQLSRC209 names these two in its message.
    [Fact]
    public void All_Dialects_ArePostgresAndSqlServer() =>
        SqlDescribableDialects
            .All(UnreleasedEngines.Off)
            .Select(SqlDialectName.Canonical)
            .ShouldBe(["postgres", "mssql"]);

    // All is built from the enum, so a new engine is describable once its dialect has an arm of DialectOf, and the
    // engine of each dialect of All is that engine, in the enum's order.
    [Fact]
    public void All_EnginesOfItsDialects_AreTheEnumInOrder() =>
        SqlDescribableDialects
            .All(UnreleasedEngines.Off)
            .Select(dialect => SqlDescribableDialects.EngineOf(dialect, UnreleasedEngines.Off))
            .ShouldBe(DatabaseEngines.All);

    [Fact]
    public void Contains_EveryDialect_IsTrueForTheTwoAlone()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            SqlDescribableDialects
                .Contains(dialect, UnreleasedEngines.Off)
                .ShouldBe(dialect is SqlDialect.PostgreSql or SqlDialect.SqlServer, dialect.ToString());
        }
    }

    // A dialect that becomes describable needs an engine of its own, or its type override is read by another's rules.
    [Fact]
    public void EngineOf_DescribableDialects_EachHasAnEngineOfItsOwn() =>
        SqlDescribableDialects
            .All(UnreleasedEngines.Off)
            .Select(dialect => SqlDescribableDialects.EngineOf(dialect, UnreleasedEngines.Off))
            .Distinct()
            .Count()
            .ShouldBe(SqlDescribableDialects.All(UnreleasedEngines.Off).Length);

    [Fact]
    public void EngineOf_EveryDialect_IsSqlServerForMssqlAndPostgresOtherwise()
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
    public void DialectOf_EachEngine_IsTheDescribableDialectOfThatEngine()
    {
        foreach (var engine in DatabaseEngines.All)
        {
            var dialect = SqlDescribableDialects.DialectOf(engine);

            SqlDescribableDialects.Contains(dialect, UnreleasedEngines.Off).ShouldBeTrue(engine.ToString());
            SqlDescribableDialects.OwnEngineOf(dialect).ShouldBe(engine);
        }
    }

    [Fact]
    public void All_EitherSwitch_NamesTheTwoWhileNothingIsHeld() =>
        SqlDescribableDialects
            .All(UnreleasedEngines.Off)
            .ShouldBe(SqlDescribableDialects.All(new UnreleasedEngines(true)));

    [Fact]
    public void EachMember_EitherSwitch_AgreesForEveryDialectWhileNothingIsHeld()
    {
        var on = new UnreleasedEngines(true);
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            var off = UnreleasedEngines.Off;
            SqlDescribableDialects.Contains(dialect, on).ShouldBe(SqlDescribableDialects.Contains(dialect, off));
            SqlDescribableDialects.EngineOf(dialect, on).ShouldBe(SqlDescribableDialects.EngineOf(dialect, off));
            SqlDescribableDialects
                .DescribingEngineOf(dialect, on)
                .ShouldBe(SqlDescribableDialects.DescribingEngineOf(dialect, off));
            foreach (var unreleased in new[] { off, on })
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

    [Fact]
    public void OwnEngineOf_EveryDialect_IsTheInverseOfDialectOfAndNullOtherwise()
    {
        foreach (var engine in DatabaseEngines.All)
        {
            SqlDescribableDialects.OwnEngineOf(SqlDescribableDialects.DialectOf(engine)).ShouldBe(engine);
        }

        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            if (dialect is not (SqlDialect.PostgreSql or SqlDialect.SqlServer))
            {
                SqlDescribableDialects.OwnEngineOf(dialect).ShouldBeNull(dialect.ToString());
            }
        }
    }

    [Fact]
    public void GateOf_EveryDialect_IsOffWhileNothingIsHeld()
    {
        foreach (var dialect in Enum.GetValues<SqlDialect>())
        {
            SqlDescribableDialects.GateOf(dialect).ShouldBe(UnreleasedEngines.Off, dialect.ToString());
        }
    }
}
