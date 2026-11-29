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
        Entry(hash: "h", database: "app").IsCurrentFor(hash, database).ShouldBe(expected);

    [Fact]
    public void IsCurrentFor_EntryWithoutADatabase_DoesNotHold() =>
        Entry(hash: "h", database: null).IsCurrentFor("h", "app").ShouldBeFalse();

    [Theory]
    [InlineData(SidecarValues.Engine.Postgres)]
    [InlineData(SidecarValues.Engine.SqlServer)]
    public void IsCurrentFor_RevisionOfItsEngine_IsTrue(string engine) =>
        Entry(hash: "h", engine: engine).IsCurrentFor("h", "app").ShouldBeTrue();

    [Fact]
    public void IsCurrentFor_LowerRevision_IsFalse() =>
        (Entry(hash: "h") with { DescriberRevision = DescriberRevisions.Postgres - 1 })
            .IsCurrentFor("h", "app")
            .ShouldBeFalse();

    [Fact]
    public void IsCurrentFor_HigherRevision_IsFalse() =>
        (Entry(hash: "h") with { DescriberRevision = DescriberRevisions.Postgres + 1 })
            .IsCurrentFor("h", "app")
            .ShouldBeFalse();

    // The tool that wrote an entry does not decide whether it is current.
    [Fact]
    public void IsCurrentFor_OtherToolVersion_IsTrue() =>
        Entry(hash: "h", toolVersion: "0.0.1").IsCurrentFor("h", "app").ShouldBeTrue();

    [Fact]
    public void IsCurrentFor_UnknownEngine_IsFalse() =>
        (Entry(hash: "h") with { Engine = "oracle" }).IsCurrentFor("h", "app").ShouldBeFalse();
}
