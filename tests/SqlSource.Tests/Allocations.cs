using System;

namespace SqlSource.Tests;

// What code allocates, by the count the runtime keeps for the current thread.  Two things add to a measure now and
// then, both by collections that any thread's allocations can bring:
//
// - A background collection adds up to 8 KB to the thread's count, the size of the piece of the heap a thread is given
//   to allocate from, even when the thread allocates nothing.  A scratch program read 0 to 7,984 bytes for a loop that
//   allocates nothing while other threads allocated, and always 0 with DOTNET_gcConcurrent=0.
// - A gen-2 collection under memory pressure empties ArrayPool<T>.Shared, the arrays held by each thread included, and
//   the next calls that rent allocate their arrays again.
//
// Neither takes anything away, so the least of a few measures is what the code allocates; an allocation the code makes
// of its own is in every measure.  On code whose allocations tier-up moves, as the parser's, the least can be a low
// the code passes through, so it suits an exact number only on code tier-up leaves alone, and otherwise a budget
// with room.
internal static class Allocations
{
    public const int Iterations = 20;

    private const int Measures = 5;

    private const int Pairs = 51;

    // The bytes that Iterations calls allocate, the least of Measures measures, once the first calls have paid for
    // one-off work and filled the pool.  Generic, so that a result that is a struct is not boxed; the last result is
    // kept alive after the measures, so the runtime cannot drop the call.  Not within one: that boxes a struct, and in
    // Release the box was counted in the measure.
    public static long Of<T>(Func<T> call)
    {
        T? last = default;
        _ = Measure(call, Iterations, ref last);

        var least = long.MaxValue;
        for (var measure = 0; measure < Measures; measure++)
        {
            least = Math.Min(least, Measure(call, Iterations, ref last));
        }

        GC.KeepAlive(last);
        return least;
    }

    // The bytes that one call allocates beyond one of the baseline, the median of Pairs pairs of calls, once the first
    // calls have paid for one-off work and filled the pool.  The runtime replaces the code as it runs, in steps that
    // move what a call allocates down and, in Release, partly back up, so two measures either side of a step differ by
    // more or less than the calls do.  Each step falls in one pair, as what a collection adds does, and the median
    // leaves those pairs out.  A measure is one call, the shortest there is: while other threads collected every few
    // milliseconds, the median of 5 pairs of 20 calls of the sidecar reader was off in most runs, and of 51 pairs of
    // one call in none.
    public static long Added<T>(Func<T> call, Func<T> baseline)
    {
        T? last = default;
        _ = Measure(call, Iterations, ref last);
        _ = Measure(baseline, Iterations, ref last);

        var differences = new long[Pairs];
        for (var pair = 0; pair < Pairs; pair++)
        {
            var allocated = Measure(call, 1, ref last);
            differences[pair] = allocated - Measure(baseline, 1, ref last);
        }

        GC.KeepAlive(last);
        Array.Sort(differences);
        return differences[Pairs / 2];
    }

    private static long Measure<T>(Func<T> call, int calls, ref T? last)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < calls; iteration++)
        {
            last = call();
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
