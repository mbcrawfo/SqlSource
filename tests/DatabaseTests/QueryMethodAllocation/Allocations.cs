using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

// Every test counts what every thread of the process allocates, so no two run at once, and the collections of the two
// engines run one after the other.
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace SqlSource.DatabaseTests.QueryMethodAllocation;

// What a test measures with: the calls made before the first pair to warm both methods up, the pairs of calls, and the
// least bytes a call of either method must allocate for the measure to be of the call at all.
internal sealed record MeasureSettings(int WarmUpCalls, int Pairs, long LeastBytesPerCall);

// The checks and the assertions of the allocation tests of both engines: each measure first checks the result of one
// call of each method, then measures through CallAllocations, which explains the measure.
internal static class Allocations
{
    // Puts the connection in the state a test measures in: opened for Open, left as it is for Closed.
    public static Task InStateAsync(DbConnection connection, ConnectionState state, CancellationToken cancellationToken)
    {
        if (state == ConnectionState.Open)
        {
            return connection.OpenAsync(cancellationToken);
        }

        return state == ConnectionState.Closed
            ? Task.CompletedTask
            : throw new ArgumentOutOfRangeException(
                nameof(state),
                state,
                "A test measures an open or a closed connection."
            );
    }

    // InStateAsync for a synchronous test: opens the connection for Open, and leaves it as it is for Closed.
    public static void InState(DbConnection connection, ConnectionState state)
    {
        if (state == ConnectionState.Open)
        {
            connection.Open();
            return;
        }

        if (state != ConnectionState.Closed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(state),
                state,
                "A test measures an open or a closed connection."
            );
        }
    }

    // Checks one call's result of each method, then holds the generated method to allocating no more than the margin
    // beyond the hand-written one.
    public static async Task ShouldAllocateNoMoreThanByHandAsync<TGenerated, TByHand, TResult>(
        Func<Task<TGenerated>> generated,
        Func<Task<TByHand>> byHand,
        Action<TResult> check,
        long marginInBytesPerCall,
        MeasureSettings settings
    )
        where TGenerated : TResult
        where TByHand : TResult
    {
        var pairs = await MeasureAsync(generated, byHand, check, settings);
        ShouldAllocateAtMostBeyondByHand(pairs, settings, marginInBytesPerCall);
    }

    // Checks one call's result of each method, then holds the generated method to allocating at least the saving less
    // than the hand-written one.
    public static async Task ShouldSaveAtLeastAsync<TGenerated, TByHand, TResult>(
        Func<Task<TGenerated>> generated,
        Func<Task<TByHand>> byHand,
        Action<TResult> check,
        long leastSavingInBytesPerCall,
        MeasureSettings settings
    )
        where TGenerated : TResult
        where TByHand : TResult
    {
        var pairs = await MeasureAsync(generated, byHand, check, settings);
        ShouldAllocateAtMostBeyondByHand(pairs, settings, -leastSavingInBytesPerCall);
    }

    // ShouldAllocateNoMoreThanByHandAsync for a synchronous method.
    public static void ShouldAllocateNoMoreThanByHand<TGenerated, TByHand, TResult>(
        Func<TGenerated> generated,
        Func<TByHand> byHand,
        Action<TResult> check,
        long marginInBytesPerCall,
        MeasureSettings settings
    )
        where TGenerated : TResult
        where TByHand : TResult
    {
        var pairs = Measure(generated, byHand, check, settings);
        ShouldAllocateAtMostBeyondByHand(pairs, settings, marginInBytesPerCall);
    }

    // ShouldSaveAtLeastAsync for a synchronous method.
    public static void ShouldSaveAtLeast<TGenerated, TByHand, TResult>(
        Func<TGenerated> generated,
        Func<TByHand> byHand,
        Action<TResult> check,
        long leastSavingInBytesPerCall,
        MeasureSettings settings
    )
        where TGenerated : TResult
        where TByHand : TResult
    {
        var pairs = Measure(generated, byHand, check, settings);
        ShouldAllocateAtMostBeyondByHand(pairs, settings, -leastSavingInBytesPerCall);
    }

    // Each method allocated more than the least for a call, so that the measure is of the call, and the generated one
    // at most the given bytes beyond the hand-written one: the margin, or a saving negated.
    private static void ShouldAllocateAtMostBeyondByHand(
        CallPairs pairs,
        MeasureSettings settings,
        long mostBytesBeyondByHand
    )
    {
        pairs.Generated.Bytes.ShouldBeGreaterThan(settings.LeastBytesPerCall);
        pairs.ByHand.Bytes.ShouldBeGreaterThan(settings.LeastBytesPerCall);
        pairs.GeneratedBeyondByHand.ShouldBeLessThanOrEqualTo(mostBytesBeyondByHand);
    }

    // Calls the generated method, then the hand-written one, once each and checks each result, before the warm-up of
    // the measure.
    private static CallPairs Measure<TGenerated, TByHand, TResult>(
        Func<TGenerated> generated,
        Func<TByHand> byHand,
        Action<TResult> check,
        MeasureSettings settings
    )
        where TGenerated : TResult
        where TByHand : TResult
    {
        check(generated());
        check(byHand());
        var pairs = CallAllocations.Measure(generated, byHand, settings.WarmUpCalls, settings.Pairs);
        TestContext.Current.TestOutputHelper?.WriteLine($"Of {settings.Pairs} pairs of calls, {pairs}.");
        return pairs;
    }

    // Measure for an asynchronous method.
    private static async Task<CallPairs> MeasureAsync<TGenerated, TByHand, TResult>(
        Func<Task<TGenerated>> generated,
        Func<Task<TByHand>> byHand,
        Action<TResult> check,
        MeasureSettings settings
    )
        where TGenerated : TResult
        where TByHand : TResult
    {
        check(await generated());
        check(await byHand());
        var pairs = await CallAllocations.MeasureAsync(generated, byHand, settings.WarmUpCalls, settings.Pairs);
        TestContext.Current.TestOutputHelper?.WriteLine($"Of {settings.Pairs} pairs of calls, {pairs}.");
        return pairs;
    }
}
