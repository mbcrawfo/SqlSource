using System;
using System.Collections.Generic;
using System.Linq;

namespace SqlSource.Repository;

// Which database test projects a change to a path can affect, in the words of tools/test-scopes.txt: None runs no
// engine's container projects, All runs every engine's, those declared later included, and a list runs those of the
// engines it names.  It holds the names and not a mask over the declared engines, so that it prints itself in the
// file's words without the file's table.
public readonly struct TestScope : IEquatable<TestScope>
{
    private readonly string[]? _engines;

    private TestScope(string[]? engines, bool all)
    {
        _engines = engines;
        IsAll = all;
    }

    // The default value.
    public static TestScope None => default;

    public static TestScope All { get; } = new(null, true);

    public bool IsAll { get; }

    // The engines of a list, in the order given; empty for None and All.
    public IReadOnlyList<string> Engines => _engines ?? [];

    // A list of one or more engines.  TestScopes.Parse gives the names in the order of the file's engine lines, so
    // that two lines that name the same engines in another order are one scope.
    public static TestScope For(params string[] engines)
    {
        if (engines.Length == 0)
        {
            throw new ArgumentException("A list of engines names at least one.", nameof(engines));
        }

        return new([.. engines], false);
    }

    public static bool operator ==(TestScope left, TestScope right) => left.Equals(right);

    public static bool operator !=(TestScope left, TestScope right) => !left.Equals(right);

    public bool Includes(string engine) => IsAll || Engines.Contains(engine, StringComparer.Ordinal);

    public bool Equals(TestScope other) =>
        IsAll == other.IsAll && Engines.SequenceEqual(other.Engines, StringComparer.Ordinal);

    public override bool Equals(object? obj) => obj is TestScope other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(IsAll);
        foreach (var engine in Engines)
        {
            hash.Add(engine, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    public override string ToString()
    {
        if (IsAll)
        {
            return "all";
        }

        return _engines is null ? "none" : string.Join(',', _engines);
    }
}
