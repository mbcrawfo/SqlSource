using System;

namespace SqlSource.Tests;

// What a call allocates beyond a baseline, the median of a few pairs of measures.  The runtime replaces the code as it
// runs, in steps that move what a call allocates down and, in Release, partly back up, so two measures either side of a
// step differ by more or less than the calls do.  Each step falls in one pair, as a collection that empties the shared
// pool does, and the median leaves those pairs out.
internal static class PairedAllocations
{
    private const int Pairs = 5;

    // The bytes that one call allocates beyond one of the baseline, each measured over a number of calls.
    public static double Added<T>(Func<T> call, Func<T> baseline)
    {
        // The first calls pay for one-off work: JIT compilation, static initialisers and the shared buffer pool.
        _ = AllocatedBy(call);
        _ = AllocatedBy(baseline);

        var differences = new long[Pairs];
        for (var pair = 0; pair < Pairs; pair++)
        {
            var allocated = AllocatedBy(call);
            differences[pair] = allocated - AllocatedBy(baseline);
        }

        Array.Sort(differences);
        return differences[Pairs / 2] / (double)PooledAllocations.Iterations;
    }

    private static long AllocatedBy<T>(Func<T> call)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < PooledAllocations.Iterations; iteration++)
        {
            _ = call();
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
