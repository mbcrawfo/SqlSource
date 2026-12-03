using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace SqlSource.Testing;

// The assemblies of the runtime the tests run on, as metadata references that are read once.
//
// Like the other files of this library, it stays within Roslyn 4.14.0, since tests/SqlSource.Tests.RoslynFloor
// references it.
internal static class RuntimeReferences
{
    private static readonly ImmutableArray<(string Path, MetadataReference Reference)> Entries =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(System.IO.Path.PathSeparator)
            .Select(path => (path, MetadataReference.CreateFromFile(path))),
    ];

    // Every assembly of the runtime, the test project's own included.
    public static ImmutableArray<MetadataReference> All { get; } = Except(_ => false);

    // Every assembly of the runtime but those whose path the predicate accepts.
    public static ImmutableArray<MetadataReference> Except(Func<string, bool> leftOut) =>
        [.. Entries.Where(entry => !leftOut(entry.Path)).Select(entry => entry.Reference)];
}
