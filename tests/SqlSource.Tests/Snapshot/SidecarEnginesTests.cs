using System;
using System.Linq;
using System.Reflection;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Settings;
using SqlSource.Snapshot;
using Xunit;

namespace SqlSource.Tests.Snapshot;

public sealed class SidecarEnginesTests
{
    // Each name the format knows has a member of its own, so the reader and the revision cannot read it as another's.
    [Fact]
    public void Of_EachEngineOfTheFormat_IsAMemberOfItsOwn()
    {
        var members = EngineNames().Select(SidecarEngines.Of).ToArray();

        members.ShouldNotContain(SidecarEngine.Other);
        members.ShouldBeUnique();
    }

    // A member that no name gives is a switch arm no file can reach.
    [Fact]
    public void Of_EveryMemberButOther_IsGivenByANameOfTheFormat() =>
        EngineNames()
            .Select(SidecarEngines.Of)
            .ShouldBe(Enum.GetValues<SidecarEngine>().Where(static member => member != SidecarEngine.Other), true);

    // The name comes from a file, so any other text is an engine this version does not know, and nothing throws.
    [Theory]
    [InlineData("sqlite")]
    [InlineData("")]
    [InlineData("Postgres")]
    [InlineData("MSSQL")]
    [InlineData("postgres ")]
    public void Of_AnyOtherName_IsOther(string engine) => SidecarEngines.Of(engine).ShouldBe(SidecarEngine.Other);

    // Snapshot/ may not use Parsing/ or Settings/, so the engines' names are written twice.  A new DatabaseEngine fails
    // here until the format knows its name, and then the build lists the switches over SidecarEngine.
    [Fact]
    public void Engine_Names_AreTheCanonicalNamesOfTheDescribableDialects() =>
        EngineNames()
            .ShouldBe(
                DatabaseEngines.All.Select(static engine =>
                    SqlDialectName.Canonical(SqlDescribableDialects.DialectOf(engine))
                ),
                true
            );

    private static string[] EngineNames() =>
        [
            .. typeof(SidecarValues.Engine)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(static field => (string)field.GetRawConstantValue()!),
        ];
}
