using System;
using System.IO;
using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Testing;
using SqlSource.Testing.Snapshot;
using SqlSource.Tool.Describing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing;

// What a run finds beside a .sql file: whether a newer tool described one of its entries.
public sealed class SidecarOnDiskTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private SidecarOnDisk ReadWith(params SidecarEntry[] entries) => ReadWith(unreleased: false, entries);

    private SidecarOnDisk ReadWith(bool unreleased, params SidecarEntry[] entries)
    {
        var sql = Path.Combine(_folder.Path, "Users.sql");
        File.WriteAllText(sql, "-- name: A\nSELECT 1;\n");
        File.WriteAllText(SidecarFormat.PathFor(sql), SidecarWriter.Write(TestSidecars.SidecarOf(entries)));
        return SidecarOnDisk.Read(sql, unreleased);
    }

    [Fact]
    public void NewerEntry_EntryOfAHigherRevision_IsTheFirstSuchEntry()
    {
        var onDisk = ReadWith(
            TestSidecars.Entry("Current"),
            TestSidecars.Entry("First", describerRevision: DescriberRevisions.Postgres + 1),
            TestSidecars.Entry("Second", describerRevision: DescriberRevisions.Postgres + 2)
        );

        onDisk.NewerEntry.ShouldNotBeNull().Name.ShouldBe("First");
    }

    [Fact]
    public void NewerEntry_EntriesOfTheCurrentAndLowerRevisions_IsNull() =>
        ReadWith(
            TestSidecars.Entry("Current"),
            TestSidecars.Entry("Lower", describerRevision: DescriberRevisions.Postgres - 1)
        )
            .NewerEntry.ShouldBeNull();

    // An engine this tool has no revision for cannot be told to be older or newer.
    [Fact]
    public void NewerEntry_EntryOfAnEngineThatHasNoRevision_IsNull() =>
        ReadWith(TestSidecars.Entry("Unknown", engine: "oracle", describerRevision: 99)).NewerEntry.ShouldBeNull();

    [Fact]
    public void NewerEntry_NoSidecar_IsNull() =>
        SidecarOnDisk.Read(Path.Combine(_folder.Path, "None.sql"), unreleased: false).NewerEntry.ShouldBeNull();

    // Off, as for a postgres file whose sidecar a person wrote by hand, an entry named as an unreleased engine is one
    // this tool has no revision for: never newer.  For a file of an engine the switch holds, past a gate, it has its
    // engine's.
    [Theory]
    [InlineData(SidecarValues.Engine.MySql, false, false)]
    [InlineData(SidecarValues.Engine.MySql, true, true)]
    [InlineData(SidecarValues.Engine.MariaDb, false, false)]
    [InlineData(SidecarValues.Engine.MariaDb, true, true)]
    public void NewerEntry_EntryOfAnUnreleasedEngineAtRevision2_IsNewerOnlyForAFileOfAHeldEngine(
        string engine,
        bool unreleased,
        bool newer
    ) =>
        (
            ReadWith(unreleased, TestSidecars.Entry("Dark", engine: engine, describerRevision: 2)).NewerEntry
            is not null
        ).ShouldBe(newer);
}
