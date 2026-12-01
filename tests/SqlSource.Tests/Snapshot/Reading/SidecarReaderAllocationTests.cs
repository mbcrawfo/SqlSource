using System;
using System.Linq;
using Shouldly;
using SqlSource.Snapshot.Reading;
using Xunit;

namespace SqlSource.Tests.Snapshot.Reading;

public sealed class SidecarReaderAllocationTests
{
    // The generator reads a sidecar again each time the file changes, so what a read allocates is
    // tracked here.  A read of the first example allocated 1.4 bytes for each character when the budget was set, the
    // same in Debug and in Release.  The budget leaves room for differences between runtimes, not for a regression:
    // lower it when the reader improves, and do not raise it to make a change pass.
    private const double BudgetInBytesPerCharacter = 1.7;

    // What reading the version of a keyless entry may add to a read.  An entry without describerRevision is read from
    // its toolVersion, which sidecars of 0.2.1 and 0.2.2 all are, so that work must not allocate.  It adds nothing:
    // Allocations.Added measured 0, in Debug and in Release, alone, under coverage and beside threads that collect.
    private const int KeylessBudgetInBytesPerEntry = 16;

    [Fact]
    public void Read_UsersExample_AllocatesWithinItsBudget()
    {
        var text = SidecarExamples.Read(SidecarExamples.Users);
        SidecarReader.Read(text).Sidecar.ShouldNotBeNull().Queries.Count.ShouldBe(4);

        var allocated = Allocations.Of(() => SidecarReader.Read(text)) / (double)Allocations.Iterations;

        (allocated / text.Length).ShouldBeLessThan(BudgetInBytesPerCharacter);
    }

    [Fact]
    public void Read_EntriesWithoutADescriberRevision_AllocateNoMoreThanEntriesWithOne()
    {
        var keyed = SidecarExamples.Read(SidecarExamples.Users);
        var keyless = string.Join(
            "\n",
            keyed.Split('\n').Where(static line => !line.Contains("\"describerRevision\"", StringComparison.Ordinal))
        );
        var read = SidecarReader.Read(keyless);
        var entries = read.Sidecar.ShouldNotBeNull(read.Error?.ToString()).Queries;
        entries.Count.ShouldBe(4);
        entries.ShouldAllBe(static entry => entry.DescriberRevision == 1);

        var extra = Allocations.Added(() => SidecarReader.Read(keyless), () => SidecarReader.Read(keyed));

        extra.ShouldBeLessThan(entries.Count * KeylessBudgetInBytesPerEntry);
    }
}
