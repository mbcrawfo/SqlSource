using System.Linq;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Repository;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Parsing;

public sealed class UnreleasedEnginesTests
{
    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData("True")]
    public void Of_TrueInAnyCase_IsOn(string value) => UnreleasedEngines.Of(value).On.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1")]
    [InlineData(" true")]
    [InlineData("false")]
    public void Of_AnythingElse_IsOff(string? value) => UnreleasedEngines.Of(value).On.ShouldBeFalse();

    // The variable that turns the switch on for a run of the tool with no project, which scripts and CI jobs set by
    // this name.
    [Fact]
    public void EnvironmentVariable_OfARunWithNoProject_IsSqlsourceUnreleasedEngines() =>
        UnreleasedEngines.EnvironmentVariable.ShouldBe("SQLSOURCE_UNRELEASED_ENGINES");

    [Fact]
    public void Off_AsWrittenAtACall_IsNotOn() => UnreleasedEngines.Off.On.ShouldBeFalse();

    [Fact]
    public void Holds_EveryEngine_IsTrueForMySqlAndMariaDbAlone()
    {
        foreach (var engine in DatabaseEngines.All)
        {
            UnreleasedEngines
                .Holds(engine)
                .ShouldBe(engine is DatabaseEngine.MySql or DatabaseEngine.MariaDb, engine.ToString());
        }
    }

    // A stubbed arm's exception names the unit that fills it.
    [Fact]
    public void FilledBy_Unit_IsNotSupportedNamingTheUnit() =>
        UnreleasedEngines.FilledBy("1-2").Message.ShouldContain("unit 1-2 ");

    // The repository's list of the engines it keeps hidden is the switch's: the canonical names of the engines that
    // Holds holds, in the enum's order.
    [Fact]
    public void Holds_Engines_AreTheDarkEnginesOfTheRepository() =>
        DatabaseEngines
            .All.Where(UnreleasedEngines.Holds)
            .Select(engine => SqlDialectName.Canonical(SqlDescribableDialects.DialectOf(engine)))
            .ShouldBe(DarkEngines.All.Select(engine => engine.Dialect));
}
