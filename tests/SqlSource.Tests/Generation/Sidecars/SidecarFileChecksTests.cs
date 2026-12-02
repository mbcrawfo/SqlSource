using System;
using System.Collections.Immutable;
using System.Linq;
using Shouldly;
using SqlSource.Diagnostics;
using SqlSource.Generation.Sidecars;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;

namespace SqlSource.Tests.Generation.Sidecars;

public sealed class SidecarFileChecksTests
{
    private const string Path = "/app/Users.sql.json";

    // A sidecar of this format whose file and GetUser entry are of the given tool versions and ListUsers of this
    // release's, with GetUser and ListUsers of the given revisions, read as the generator reads it.
    private static SidecarFile FileOf(
        string toolVersion,
        string getUserToolVersion,
        int getUser,
        int listUsers,
        string engine = "postgres"
    ) =>
        FileOfText(
            SidecarWriter.Write(
                new Sidecar(
                    SidecarFormat.Version,
                    toolVersion,
                    new EquatableArray<SidecarEntry>([
                        TestSidecars.Entry(
                            "GetUser",
                            engine: engine,
                            toolVersion: getUserToolVersion,
                            describerRevision: getUser
                        ),
                        TestSidecars.Entry("ListUsers", engine: engine, describerRevision: listUsers),
                    ])
                )
            )
        );

    private static SidecarFile FileOfText(string text) =>
        SidecarFileReader.Read(
            new SidecarInput(new InMemoryAdditionalText(Path, text), "app/Users.sql"),
            TestContext.Current.CancellationToken
        );

    private static int Current => DescriberRevisions.Postgres;

    private static (Sidecar? Sidecar, ImmutableArray<DiagnosticInfo> Diagnostics) Check(SidecarFile file)
    {
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
        var sidecar = SidecarFileChecks.Read(file, diagnostics);
        return (sidecar, diagnostics.ToImmutable());
    }

    [Fact]
    public void Read_EntriesOfTheCurrentRevision_DoesNotWarn()
    {
        var file = FileOf(PackageVersion.Prefix, PackageVersion.Prefix, Current, Current);

        var (sidecar, diagnostics) = Check(file);

        diagnostics.ShouldBeEmpty();
        sidecar.ShouldBe(file.Result.Sidecar);
    }

    // A release that describes as the last does needs no new sidecar, whatever its tool version.
    [Fact]
    public void Read_OtherToolVersionsOfTheCurrentRevision_DoesNotWarn()
    {
        var file = FileOf("99.0.0", "99.0.0", Current, Current);

        var (sidecar, diagnostics) = Check(file);

        diagnostics.ShouldBeEmpty();
        sidecar.ShouldNotBeNull().ShouldBe(file.Result.Sidecar);
    }

    // What a git merge can leave: a file of this release that holds an entry of an earlier one.
    [Fact]
    public void Read_OneEntryOfALowerRevision_WarnsSqlsrc240AtItsKey()
    {
        var file = FileOf(PackageVersion.Prefix, PackageVersion.Prefix, Current, Current - 1);

        var (sidecar, diagnostics) = Check(file);

        diagnostics
            .ShouldHaveSingleItem()
            .ShouldBe(
                DiagnosticInfo.Create(
                    SqlDiagnostics.SidecarEntryDescribedEarlier,
                    file.EntryLocations[1],
                    "ListUsers",
                    PackageVersion.Prefix,
                    PackageVersion.Prefix,
                    "postgres"
                )
            );
        sidecar.ShouldNotBeNull().ShouldBe(file.Result.Sidecar);
    }

    [Fact]
    public void Read_TwoEntriesOfALowerRevision_WarnsOnceAtTheFirst()
    {
        var file = FileOf(PackageVersion.Prefix, "0.0.1", Current - 1, Current - 1);

        var (sidecar, diagnostics) = Check(file);

        diagnostics
            .ShouldHaveSingleItem()
            .ShouldBe(
                DiagnosticInfo.Create(
                    SqlDiagnostics.SidecarEntryDescribedEarlier,
                    file.EntryLocations[0],
                    "GetUser",
                    "0.0.1",
                    PackageVersion.Prefix,
                    "postgres"
                )
            );
        _ = sidecar.ShouldNotBeNull();
    }

    [Fact]
    public void Read_EntryOfAHigherRevision_DoesNotWarn()
    {
        var file = FileOf(PackageVersion.Prefix, PackageVersion.Prefix, Current + 1, Current);

        var (sidecar, diagnostics) = Check(file);

        diagnostics.ShouldBeEmpty();
        _ = sidecar.ShouldNotBeNull();
    }

    // An entry without the key that this release wrote is read as revision 1, which is current, so it does not warn.
    [Fact]
    public void Read_EntryWithoutTheRevisionKey_DoesNotWarn()
    {
        var text = SidecarWriter.Write(
            new Sidecar(
                SidecarFormat.Version,
                PackageVersion.Prefix,
                new EquatableArray<SidecarEntry>([TestSidecars.Entry("GetUser")])
            )
        );
        var without = text.Replace("\"describerRevision\": 1,", "", StringComparison.Ordinal);
        without.ShouldNotBe(text);

        var (sidecar, diagnostics) = Check(FileOfText(without));

        diagnostics.ShouldBeEmpty();
        _ = sidecar.ShouldNotBeNull();
    }

    [Fact]
    public void Read_EntryOfAnUnknownEngine_DoesNotWarn()
    {
        var file = FileOf(PackageVersion.Prefix, PackageVersion.Prefix, 0, 0, engine: "oracle");

        var (sidecar, diagnostics) = Check(file);

        diagnostics.ShouldBeEmpty();
        _ = sidecar.ShouldNotBeNull();
    }

    // The kind is passed as its number, since the enum is internal and a test method is public.
    [Theory]
    [InlineData((int)SidecarErrorKind.InvalidJson, null, "it is not one JSON object")]
    [InlineData((int)SidecarErrorKind.MissingKey, "hash", "'hash' is missing")]
    [InlineData((int)SidecarErrorKind.WrongType, "hash", "'hash' has a value of the wrong type")]
    [InlineData((int)SidecarErrorKind.DuplicateKey, "GetUser", "'GetUser' is written twice")]
    [InlineData((int)SidecarErrorKind.OrdinalMismatch, "3", "the ordinal 3 is not the position of its element")]
    [InlineData((int)SidecarErrorKind.ColumnsWithoutRows, null, "it has columns for a query without rows")]
    [InlineData((int)SidecarErrorKind.UnknownResultKind, "some", "'some' is not a result kind")]
    public void ReasonOf_Error_SaysWhatIsWrong(int kind, string? argument, string reason) =>
        SidecarFileChecks.ReasonOf(new SidecarError((SidecarErrorKind)kind, default, argument)).ShouldBe(reason);

    // A kind added to the reader gets a reason of its own, and never reads as another kind.
    [Fact]
    public void ReasonOf_EveryKind_HasAReasonOfItsOwn()
    {
        var reasons = Enum.GetValues<SidecarErrorKind>()
            .Select(kind => SidecarFileChecks.ReasonOf(new SidecarError(kind, default, "x")))
            .ToArray();

        reasons.ShouldBeUnique();
    }
}
