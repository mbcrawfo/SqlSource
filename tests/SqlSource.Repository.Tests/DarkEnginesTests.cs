using System.Linq;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests;

public sealed class DarkEnginesTests
{
    [Fact]
    public void All_Engines_AreMySqlAndMariaDb() =>
        DarkEngines
            .All.Select(engine => (engine.Dialect, engine.DisplayName, engine.SiteFolder))
            .ShouldBe([("mysql", "MySQL", "mysql"), ("mariadb", "MariaDB", "mariadb")]);

    [Fact]
    // The refusals of the family's open (1-4): a server of the other engine, and NoBackslashEscapes on a server
    // without the mode.
    public void Diagnostics_Today_AreTheRefusalsOfTheFamilysOpen() =>
        DarkEngines.Diagnostics.ShouldBe(["SQLSRC300", "SQLSRC301"]);

    [Theory]
    [InlineData("mysql", true)]
    [InlineData("mariadb", true)]
    [InlineData("MySQL", false)]
    [InlineData("postgres", false)]
    [InlineData("mssql", false)]
    public void HoldsDialect_Text_IsAnswered(string dialect, bool expected) =>
        DarkEngines.HoldsDialect(dialect).ShouldBe(expected);

    [Theory]
    [InlineData("SQLSRC209", false)]
    [InlineData("SQLSRC999", false)]
    public void HoldsDiagnostic_UnheldId_IsFalse(string id, bool expected) =>
        DarkEngines.HoldsDiagnostic(id).ShouldBe(expected);

    [Theory]
    [InlineData("mysql", true)]
    [InlineData("mariadb", true)]
    [InlineData("postgresql", false)]
    [InlineData("sqlserver", false)]
    public void HoldsSiteFolder_Text_IsAnswered(string folder, bool expected) =>
        DarkEngines.HoldsSiteFolder(folder).ShouldBe(expected);
}
