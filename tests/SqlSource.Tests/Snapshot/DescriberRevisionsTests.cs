using System.Linq;
using System.Reflection;
using Shouldly;
using SqlSource.Snapshot;
using Xunit;
using static SqlSource.Testing.Snapshot.TestSidecars;

namespace SqlSource.Tests.Snapshot;

public sealed class DescriberRevisionsTests
{
    [Fact]
    public void FirstRevisedRelease_AsDeclared_IsTheReleaseThatRevisionOneDescribes() =>
        DescriberRevisions.FirstRevisedRelease.ShouldBe("0.2.1");

    [Fact]
    public void FirstParts_JoinedWithDots_AreThoseOfTheFirstRevisedRelease() =>
        $"{DescriberRevisions.FirstMajor}.{DescriberRevisions.FirstMinor}.{DescriberRevisions.FirstPatch}".ShouldBe(
            DescriberRevisions.FirstRevisedRelease
        );

    // An engine of the format has a describer, and a revision of 0 would leave none of its entries current.  Each is
    // asked as for a file of an engine the switch holds, past a gate.
    [Fact]
    public void Of_EachEngineOfTheFormat_IsAtLeastOne()
    {
        var names = typeof(SidecarValues.Engine)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(static field => (string)field.GetRawConstantValue()!);

        foreach (var name in names)
        {
            DescriberRevisions.Of(name, unreleased: true).ShouldNotBeNull(name).ShouldBeGreaterThanOrEqualTo(1, name);
        }
    }

    // 0.2.1 and later; the parts are compared as numbers, and anything after '-' or '+' is ignored.
    [Theory]
    [InlineData("0.2.1")]
    [InlineData("0.2.2")]
    [InlineData("0.2.1-dev")]
    [InlineData("0.2.1+meta")]
    [InlineData("0.3.0")]
    [InlineData("0.10.0")]
    [InlineData("1.0.0")]
    public void OfUnrevised_ToolVersionOfTheFirstRevisedReleaseOrLater_IsOne(string toolVersion) =>
        DescriberRevisions.OfUnrevised(toolVersion).ShouldBe(1);

    // Earlier, or no version of three numbers: no entry of it is current.
    [Theory]
    [InlineData("0.2.0")]
    [InlineData("0.1.0")]
    [InlineData("0.2.0-beta.5")]
    [InlineData("fixture")]
    [InlineData("replay")]
    [InlineData("")]
    [InlineData("0.2")]
    [InlineData("0.2.1.0")]
    [InlineData("a.b.c")]
    [InlineData("0.2.x")]
    [InlineData("0.2.-1")]
    [InlineData("-0.2.1")]
    [InlineData("0..1")]
    [InlineData("0.2.")]
    [InlineData(".2.1")]
    [InlineData("0.2.1.")]
    [InlineData("0. 2.1")]
    [InlineData("+0.2.1")]
    [InlineData("0.2.99999999999")]
    public void OfUnrevised_ToolVersionBeforeItOrUnreadable_IsZero(string toolVersion) =>
        DescriberRevisions.OfUnrevised(toolVersion).ShouldBe(0);

    // The entries as the reader makes them: the version of the tool that wrote one gives its revision, which decides
    // whether it is current.
    [Theory]
    [InlineData("0.2.0", false)]
    [InlineData("0.2.1", true)]
    public void IsCurrentFor_EntryWithoutARevisionOfThatTool_IsCurrentFromTheFirstRevisedRelease(
        string toolVersion,
        bool expected
    ) =>
        (
            Entry(hash: "h", toolVersion: toolVersion) with
            {
                DescriberRevision = DescriberRevisions.OfUnrevised(toolVersion),
            }
        )
            .IsCurrentFor("h", "app", unreleased: false)
            .ShouldBe(expected);

    // Off, an entry named as an unreleased engine is read as one this version does not know, as it was before the
    // engines: a sidecar a person wrote by hand gains no warning and no other status.
    [Theory]
    [InlineData(SidecarValues.Engine.MySql)]
    [InlineData(SidecarValues.Engine.MariaDb)]
    public void Of_UnreleasedEngineNotAskedForAFileOfAHeldEngine_IsNull(string engine) =>
        DescriberRevisions.Of(engine, unreleased: false).ShouldBeNull();

    [Theory]
    [InlineData(SidecarValues.Engine.MySql, DescriberRevisions.MySql)]
    [InlineData(SidecarValues.Engine.MariaDb, DescriberRevisions.MariaDb)]
    public void Of_UnreleasedEngineAskedForAFileOfAHeldEngine_IsItsRevision(string engine, int revision) =>
        DescriberRevisions.Of(engine, unreleased: true).ShouldBe(revision);

    // The switch reaches only the engines it holds.
    [Theory]
    [InlineData(SidecarValues.Engine.Postgres, false)]
    [InlineData(SidecarValues.Engine.Postgres, true)]
    [InlineData(SidecarValues.Engine.SqlServer, false)]
    [InlineData(SidecarValues.Engine.SqlServer, true)]
    public void Of_ReleasedEngine_IsItsRevisionEitherWay(string engine, bool unreleased) =>
        DescriberRevisions.Of(engine, unreleased).ShouldBe(1);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Of_UnknownEngine_IsNullEitherWay(bool unreleased) =>
        DescriberRevisions.Of("oracle", unreleased).ShouldBeNull();
}
