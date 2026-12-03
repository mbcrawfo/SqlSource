using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SqlSource.Diagnostics;
using SqlSource.Generation.Models;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Settings;
using SqlSource.Settings.Libraries;

namespace SqlSource.Generation.Methods;

/// <summary>
/// The libraries a type's queries use: <c>SQLSRC281</c> for a library that is on and that the project cannot use, the
/// libraries that each query's models and conversions use, with whether one is older than its floor, and those whose
/// generated conversions a method calls.  It reads no state of a plan.
/// </summary>
internal static class MethodLibraries
{
    /// <summary>
    /// SQLSRC281 for each entry that turns a library on for the query whose assemblies the project does not reference
    /// for its engine: at a marker of the query's file, whose text any edit of the marker parses again, or, for a
    /// settings file's member, as a use without its position, which SettingsFileLibraryUse.Locate finds in the file as
    /// it is now.  Distinct makes each one for each place and engine, whatever the number of queries and types it
    /// reaches.  A query without models has its own error.
    /// </summary>
    public static void AddUnavailableLibraries(
        MethodsInput input,
        DatabaseEngine engine,
        UsableQuery usable,
        ImmutableArray<DiagnosticInfo>.Builder diagnostics,
        ImmutableArray<SettingsFileLibraryUse>.Builder libraryUses
    )
    {
        if (input.Files[usable.FileIndex].Find(usable.QueryIndex, usable.Query.Name) is not { } models)
        {
            return;
        }

        foreach (var entry in models.UnavailableLibraries)
        {
            var missing = LibraryProbe.MissingAssembliesOf(entry.Library, engine);
            if (entry.Marker is not { } marker)
            {
                // An entry without a position is a settings file's, whose place has its path.
                libraryUses.Add(new SettingsFileLibraryUse(entry.Place.Path!, entry.Library, engine, missing));
                continue;
            }

            diagnostics.Add(
                DiagnosticInfo.Create(
                    SqlDiagnostics.LibraryNotReferenced,
                    new LocationInfo(models.NameLocation.Path, marker.Span, marker.LineSpan),
                    LibraryProbe.NameOf(entry.Library),
                    engine.DatabaseName(),
                    missing
                )
            );
        }
    }

    /// <summary>
    /// The libraries that the query uses, each with its engine, added to the type's, which are made only when the first
    /// is added: of each property that a library's row typed, and of each conversion of its parameters and columns
    /// that is a library's generated one.  True when one of them is older than its floor for the engine.  By index, so
    /// that the passes box no enumerator.
    /// </summary>
    public static bool AddUsedLibraries(
        MethodsInput input,
        DatabaseEngine engine,
        QueryModels models,
        MethodInput? methodInput,
        MethodOutput? methodOutput,
        ref HashSet<LibraryUse>? used
    )
    {
        var isBelowTheFloor = false;
        AddProperties(input, engine, models.Input, ref used, ref isBelowTheFloor);
        AddProperties(input, engine, models.Output, ref used, ref isBelowTheFloor);
        if (methodInput is { Parameters: var parameters })
        {
            for (var index = 0; index < parameters.Count; index++)
            {
                Add(input, engine, parameters[index].Write?.Library, ref used, ref isBelowTheFloor);
            }
        }

        if (methodOutput is { Columns: var columns })
        {
            for (var index = 0; index < columns.Count; index++)
            {
                Add(input, engine, columns[index].Read?.Library, ref used, ref isBelowTheFloor);
            }
        }

        return isBelowTheFloor;
    }

    private static void AddProperties(
        MethodsInput input,
        DatabaseEngine engine,
        EquatableArray<ModelProperty>? properties,
        ref HashSet<LibraryUse>? used,
        ref bool isBelowTheFloor
    )
    {
        if (properties is not { } each)
        {
            return;
        }

        for (var index = 0; index < each.Count; index++)
        {
            Add(input, engine, each[index].Type.Library, ref used, ref isBelowTheFloor);
        }
    }

    private static void Add(
        MethodsInput input,
        DatabaseEngine engine,
        SqlLibrary? library,
        ref HashSet<LibraryUse>? used,
        ref bool isBelowTheFloor
    )
    {
        if (library is not { } value)
        {
            return;
        }

        _ = (used ??= []).Add(new LibraryUse(value, engine));
        isBelowTheFloor |= input.IsBelowTheFloor(value, engine);
    }

    /// <summary>
    /// The libraries in order, or the empty array when there are none.
    /// </summary>
    public static EquatableArray<LibraryValue> ToValues(SortedSet<SqlLibrary>? libraries) =>
        libraries is null
            ? EquatableArray<LibraryValue>.Empty
            : new EquatableArray<LibraryValue>(
                libraries.Select(static library => new LibraryValue(library)).ToImmutableArray()
            );

    /// <summary>
    /// The library of each conversion of the method that is a library's generated one, a column's read or a
    /// parameter's write, into a set made only when the first is added.
    /// </summary>
    public static void AddConversionLibraries(QueryMethod method, ref SortedSet<SqlLibrary>? libraries)
    {
        foreach (var parameter in method.Input?.Parameters ?? EquatableArray<MethodParameter>.Empty)
        {
            if (parameter.Write?.Library is { } library)
            {
                _ = (libraries ??= []).Add(library);
            }
        }

        foreach (var column in method.Output?.Columns ?? EquatableArray<MethodColumn>.Empty)
        {
            if (column.Read?.Library is { } library)
            {
                _ = (libraries ??= []).Add(library);
            }
        }
    }
}
