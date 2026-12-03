using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace SqlSource.DatabaseTests.TestHarness.EndToEnd;

// The sequences that the PostgreSQL projects send as int4_array_value, whatever driver they run.
internal static class Int4Sequences
{
    // A sequence of each kind: an array, a List<int>, an ImmutableArray<int> (an IList<int>) and a HashSet<int>, which
    // the method copies once when it is no array.
    public static IEnumerable<int> Of(string kind) =>
        kind switch
        {
            "Array" => (int[])[1, 2, 3],
            "List" => (List<int>)[1, 2, 3],
            "ImmutableArray" => (ImmutableArray<int>)[1, 2, 3],
            "HashSet" => (HashSet<int>)[3, 1, 2],
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
}
