using System;
using System.Linq;
using Shouldly;
using SqlSource.MutationReport;
using Xunit;

namespace SqlSource.Repository.Tests.MutationReport;

// The mutants that ended the test host, and whether they are so many that it was not the mutants that ended it.
public sealed class HostCrashesTests
{
    private static Mutant At(int line, MutantStatus status) =>
        new(new MutantKey("A.cs", line, 1, line, 5, "m", "r", 0), status);

    // The first row is one crash in the smallest scope, which tests 18 mutants.  The last three are of real runs: the
    // scope tool-describing-postgres with a larger thread stack, then without it, and one file of it without it.
    [Theory]
    [InlineData(1, 17, false)]
    [InlineData(0, 0, false)]
    [InlineData(6, 94, false)]
    [InlineData(6, 93, true)]
    [InlineData(2, 3487, false)]
    [InlineData(3639, 31, true)]
    [InlineData(42, 31, true)]
    public void AreTooMany_CrashedAndOtherTestedMutants_IsMoreThanSixPercent(int crashed, int others, bool tooMany)
    {
        var crashes = HostCrashes.Of([
            .. Enumerable.Range(0, crashed).Select(line => At(line, MutantStatus.RuntimeError)),
            .. Enumerable.Range(crashed, others).Select(line => At(line, MutantStatus.Killed)),
        ]);

        crashes.AreTooMany.ShouldBe(tooMany);
        crashes.Mutants.Count.ShouldBe(crashed);
        crashes.Tested.ShouldBe(crashed + others);
    }

    [Theory]
    [InlineData(nameof(MutantStatus.Killed), 1)]
    [InlineData(nameof(MutantStatus.Timeout), 1)]
    [InlineData(nameof(MutantStatus.Survived), 1)]
    [InlineData(nameof(MutantStatus.RuntimeError), 1)]
    [InlineData(nameof(MutantStatus.NoCoverage), 0)]
    [InlineData(nameof(MutantStatus.Ignored), 0)]
    [InlineData(nameof(MutantStatus.CompileError), 0)]
    [InlineData(nameof(MutantStatus.Pending), 0)]
    public void Of_Mutant_IsCountedAsTestedWhenATestRanUnderIt(string status, int tested) =>
        HostCrashes.Of([At(1, Enum.Parse<MutantStatus>(status))]).Tested.ShouldBe(tested);

    [Fact]
    public void Of_SeveralCrashed_AreOrderedByPosition() =>
        HostCrashes
            .Of([At(9, MutantStatus.RuntimeError), At(2, MutantStatus.RuntimeError), At(5, MutantStatus.Survived)])
            .Mutants.Select(mutant => mutant.StartLine)
            .ShouldBe([2, 9]);
}
