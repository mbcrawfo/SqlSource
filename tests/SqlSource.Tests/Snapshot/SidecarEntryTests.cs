using Shouldly;
using SqlSource.Snapshot;
using Xunit;
using static SqlSource.Testing.Snapshot.TestSidecars;

namespace SqlSource.Tests.Snapshot;

public sealed class SidecarEntryTests
{
    [Theory]
    [InlineData("h", "app", true)]
    // Database names are compared ignoring case, and a hash is not.
    [InlineData("h", "APP", true)]
    [InlineData("H", "app", false)]
    [InlineData("other", "app", false)]
    [InlineData("h", "other", false)]
    [InlineData("h", "", false)]
    public void IsCurrentFor_HashAndDatabase_HoldsWhenBothAreTheEntrys(string hash, string database, bool expected) =>
        Entry(hash: "h", database: "app").IsCurrentFor(hash, database, unreleased: false).ShouldBe(expected);

    [Fact]
    public void IsCurrentFor_EntryWithoutADatabase_DoesNotHold() =>
        Entry(hash: "h", database: null).IsCurrentFor("h", "app", unreleased: false).ShouldBeFalse();

    [Theory]
    [InlineData(SidecarValues.Engine.Postgres)]
    [InlineData(SidecarValues.Engine.SqlServer)]
    public void IsCurrentFor_RevisionOfItsEngine_IsTrue(string engine) =>
        Entry(hash: "h", engine: engine).IsCurrentFor("h", "app", unreleased: false).ShouldBeTrue();

    [Fact]
    public void IsCurrentFor_LowerRevision_IsFalse() =>
        (Entry(hash: "h") with { DescriberRevision = DescriberRevisions.Postgres - 1 })
            .IsCurrentFor("h", "app", unreleased: false)
            .ShouldBeFalse();

    [Fact]
    public void IsCurrentFor_HigherRevision_IsFalse() =>
        (Entry(hash: "h") with { DescriberRevision = DescriberRevisions.Postgres + 1 })
            .IsCurrentFor("h", "app", unreleased: false)
            .ShouldBeFalse();

    // The tool that wrote an entry does not decide whether it is current.
    [Fact]
    public void IsCurrentFor_OtherToolVersion_IsTrue() =>
        Entry(hash: "h", toolVersion: "0.0.1").IsCurrentFor("h", "app", unreleased: false).ShouldBeTrue();

    [Fact]
    public void IsCurrentFor_UnknownEngine_IsFalse() =>
        (Entry(hash: "h") with { Engine = "oracle" }).IsCurrentFor("h", "app", unreleased: false).ShouldBeFalse();

    // An entry named as an unreleased engine is current only when asked for a file of an engine the switch holds,
    // past a gate: off, as in a postgres file's sidecar written by hand, it is never current.
    [Theory]
    [InlineData(SidecarValues.Engine.MySql, false, false)]
    [InlineData(SidecarValues.Engine.MySql, true, true)]
    [InlineData(SidecarValues.Engine.MariaDb, false, false)]
    [InlineData(SidecarValues.Engine.MariaDb, true, true)]
    public void IsCurrentFor_EntryOfAnUnreleasedEngine_IsCurrentOnlyForAFileOfAHeldEngine(
        string engine,
        bool unreleased,
        bool expected
    ) =>
        (Entry(hash: "h") with { Engine = engine, DescriberRevision = 1 })
            .IsCurrentFor("h", "app", unreleased)
            .ShouldBe(expected);
}
