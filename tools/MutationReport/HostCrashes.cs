using System.Collections.Generic;

namespace SqlSource.MutationReport;

// The mutants of a report that ended the test host, RuntimeError in the report, and how many mutants were tested: those
// that a test ran under.  A run whose host ends whatever the mutant, as when a test overflows the stack in the code
// Stryker compiles all its mutants into, has nearly every mutant here, and Stryker counts none of them in its score.
internal sealed record HostCrashes(IReadOnlyList<MutantKey> Mutants, int Tested)
{
    // Above this share of the tested mutants it was not the mutants that ended the host.  A mutant can end it by
    // itself, as one that takes away the bound of a recursion, and the share lets such a mutant pass in the smallest
    // scope, which tests 18.  tools/README.md has the reports it was chosen from.
    public const int MostPercent = 6;

    // What Stryker logs when two attempts to capture which mutants a test reaches fail, with the exception of the
    // second, nearly always since the host ended.  It is Stryker's text, so a new version of Stryker may change it.
    public const string LostCapture = "Failed to capture per-test coverage";

    public bool AreTooMany => Mutants.Count * 100L > Tested * (long)MostPercent;

    public static HostCrashes Of(IReadOnlyList<Mutant> mutants)
    {
        var tested = 0;
        var crashed = new List<MutantKey>();
        foreach (var mutant in mutants)
        {
            if (mutant.Status == MutantStatus.RuntimeError)
            {
                tested++;
                crashed.Add(mutant.Key);
            }
            else if (mutant.Status is MutantStatus.Killed or MutantStatus.Timeout or MutantStatus.Survived)
            {
                tested++;
            }
        }

        crashed.Sort(MutantKey.ByPosition);
        return new HostCrashes(crashed, tested);
    }
}
