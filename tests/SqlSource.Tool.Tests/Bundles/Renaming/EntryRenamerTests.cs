using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;
using SqlSource.Testing.Snapshot;
using SqlSource.Tool.Bundles;
using SqlSource.Tool.Bundles.Renaming;
using SqlSource.Tool.Testing.Bundles;
using Xunit;

namespace SqlSource.Tool.Tests.Bundles.Renaming;

// The entry of expected.json renamed by the mapping of the capture and the query.
public sealed class EntryRenamerTests
{
    private static RenamingRun Run(FakeEngineRenaming engine, string query) =>
        RenamingRun.For(
            engine,
            new NameMapping(BundleRenamings.Key(1), engine.Fold, engine.Spelled),
            query,
            RenamingCopies.None
        );

    [Fact]
    public async Task Rename_RenamedQuery_HashIsOfTheRenamedQuery()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = await RenamingBundles.RawAsync();
        var engine = new FakeEngineRenaming();
        var run = Run(engine, raw.Query);
        var query = run.RenameQueryFile(raw.Query);

        var renamed = EntryRenamer.Rename(engine, run, raw.Expected.ShouldNotBeNull(), query, [], token);

        run.Refusal.ShouldBeNull();
        var entry = SidecarReader.Read(renamed.ShouldNotBeNull(), unreleased: true).Sidecar.ShouldNotBeNull().Queries[
            0
        ];
        var planned = BundleReplay.Plan(raw with { Query = query }, RenamingBundles.Engine, BundleInfos.Path, token);
        entry.Hash.ShouldBe(planned.Value.Query.Hash);
        var original = SidecarReader.Read(raw.Expected, unreleased: true).Sidecar.ShouldNotBeNull().Queries[0];
        entry.Hash.ShouldNotBe(original.Hash);
        entry.Name.ShouldBe(run.Mapping.Name(RenamingBundles.Name, quoted: false, NameClass.Query));
    }

    // The family's entry is read by the gate of its dialect, so its types are written again as the family's records:
    // read off, each would be written as its name alone.
    [Fact]
    public void Rename_EntryOfTheMySqlFamily_KeepsItsMySqlTypes()
    {
        const string Query = "-- name: Q\nSELECT id FROM users WHERE id = @id;\n";
        var token = TestContext.Current.CancellationToken;
        var type = TestSidecars.MySql("int unsigned", unsigned: true);
        var expected = SidecarWriter.Write(
            TestSidecars.SidecarOf(
                TestSidecars.Entry(
                    engine: SidecarValues.Engine.MySql,
                    parameters: [TestSidecars.Parameter(0, "id", type)],
                    columns: [TestSidecars.Column(0, "id", type)]
                )
            )
        );
        // The fake has rules for PostgreSQL's type members; the family's name and dataType are kept as written.
        var engine = new FakeEngineRenaming(
            SqlDialect.MySql,
            new Dictionary<string, FieldRule?>(StringComparer.Ordinal)
            {
                [BundleFiles.Expected + " parameters[].type.name"] = FieldRule.Fixed,
                [BundleFiles.Expected + " parameters[].type.dataType"] = FieldRule.Fixed,
                [BundleFiles.Expected + " columns[].type.name"] = FieldRule.Fixed,
                [BundleFiles.Expected + " columns[].type.dataType"] = FieldRule.Fixed,
            }
        );
        var run = Run(engine, Query);

        var renamed = EntryRenamer.Rename(engine, run, expected, run.RenameQueryFile(Query), [], token);

        run.Refusal.ShouldBeNull();
        var entry = SidecarReader.Read(renamed.ShouldNotBeNull(), unreleased: true).Sidecar.ShouldNotBeNull().Queries[
            0
        ];
        entry.Parameters[0].Type.ShouldBe(type);
        entry.Columns.ShouldNotBeNull()[0].Type.ShouldBe(type);
    }

    [Fact]
    public async Task Rename_MemberWithNoRule_IsRefusedAtItsPlace()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = await RenamingBundles.RawAsync();
        var engine = new FakeEngineRenaming();
        var run = Run(engine, raw.Query);
        var expected = raw
            .Expected.ShouldNotBeNull()
            .Replace("\"resultKind\"", "\"note\": \"secret\",\n\"resultKind\"", StringComparison.Ordinal);

        _ = EntryRenamer.Rename(engine, run, expected, run.RenameQueryFile(raw.Query), [], token);

        run.Refusal.ShouldBe(new RenamingRefusal(RefusalStep.Token, "expected.json note", "secret"));
    }
}
