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
    // PairedAllocations.Added measured 0, in Debug and in Release, alone and under coverage.
    private const int KeylessBudgetInBytesPerEntry = 16;

    [Fact]
    public void Read_UsersExample_AllocatesWithinItsBudget()
    {
        const int Iterations = 20;
        var text = SidecarExamples.Read(SidecarExamples.Users);
        SidecarReader.Read(text, unreleased: false).Sidecar.ShouldNotBeNull().Queries.Count.ShouldBe(4);

        (AllocatedPerRead(text, Iterations) / text.Length).ShouldBeLessThan(BudgetInBytesPerCharacter);
    }

    [Fact]
    public void Read_EntriesWithoutADescriberRevision_AllocateNoMoreThanEntriesWithOne()
    {
        var keyed = SidecarExamples.Read(SidecarExamples.Users);
        var keyless = string.Join(
            "\n",
            keyed.Split('\n').Where(static line => !line.Contains("\"describerRevision\"", StringComparison.Ordinal))
        );
        var read = SidecarReader.Read(keyless, unreleased: false);
        var entries = read.Sidecar.ShouldNotBeNull(read.Error?.ToString()).Queries;
        entries.Count.ShouldBe(4);
        entries.ShouldAllBe(static entry => entry.DescriberRevision == 1);

        var extra = PairedAllocations.Added(
            () => SidecarReader.Read(keyless, unreleased: false),
            () => SidecarReader.Read(keyed, unreleased: false)
        );

        extra.ShouldBeLessThan(entries.Count * KeylessBudgetInBytesPerEntry);
    }

    // The first reads pay for one-off work: JIT compilation and static initialisers.
    private static double AllocatedPerRead(string text, int iterations)
    {
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            _ = SidecarReader.Read(text, unreleased: false);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            _ = SidecarReader.Read(text, unreleased: false);
        }

        return (GC.GetAllocatedBytesForCurrentThread() - before) / (double)iterations;
    }
}
