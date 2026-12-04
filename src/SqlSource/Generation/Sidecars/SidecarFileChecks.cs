using System.Collections.Immutable;
using System.Globalization;
using SqlSource.Diagnostics;
using SqlSource.Parsing;
using SqlSource.Settings;
using SqlSource.Snapshot;
using SqlSource.Snapshot.Reading;

namespace SqlSource.Generation.Sidecars;

/// <summary>
/// The checks of a sidecar itself, before any of its entries is checked against its query: whether it can be read, its
/// format, and whether each of its entries was described as this release describes.
/// </summary>
internal static class SidecarFileChecks
{
    /// <summary>
    /// The sidecar of <paramref name="file" /> when it was read and is of this format, and null otherwise, with the
    /// error that says why.  A sidecar with an entry described by an earlier version is read, with a warning.
    /// </summary>
    /// <param name="file">The sidecar.</param>
    /// <param name="engine">
    /// The engine of the sidecar's <c>.sql</c> file, <c>ParsedSqlFile.Engine</c>, which a gate gave: an entry is asked
    /// its revision for this file, so an engine not yet released has one only in a file of an engine the switch holds.
    /// </param>
    /// <param name="diagnostics">Where the errors and the warning go.</param>
    public static Sidecar? Read(
        SidecarFile file,
        DatabaseEngine? engine,
        ImmutableArray<DiagnosticInfo>.Builder diagnostics
    )
    {
        var result = file.Result;
        if (result.Sidecar is { } sidecar)
        {
            var unreleased = engine is { } own && UnreleasedEngines.Holds(own);
            if (FirstDescribedEarlier(sidecar, unreleased) is { } index)
            {
                var entry = sidecar.Queries[index];
                diagnostics.Add(
                    DiagnosticInfo.Create(
                        SqlDiagnostics.SidecarEntryDescribedEarlier,
                        file.EntryLocations[index],
                        entry.Name,
                        entry.ToolVersion,
                        PackageVersion.Prefix,
                        entry.Engine
                    )
                );
            }

            return sidecar;
        }

        if (result.Error is { } error)
        {
            diagnostics.Add(
                DiagnosticInfo.Create(
                    SqlDiagnostics.SidecarMalformed,
                    file.ErrorLocation ?? file.Start,
                    ReasonOf(error)
                )
            );
            return null;
        }

        var version = result.FormatVersion ?? 0;
        diagnostics.Add(
            DiagnosticInfo.Create(
                version > SidecarFormat.Version
                    ? SqlDiagnostics.SidecarFormatTooNew
                    : SqlDiagnostics.SidecarFormatTooOld,
                file.Start,
                version.ToString(CultureInfo.InvariantCulture),
                SidecarFormat.Version.ToString(CultureInfo.InvariantCulture)
            )
        );
        return null;
    }

    // The index of the first entry that this release describes differently from the tool that wrote it, which is one
    // of a lower describer revision than its engine has now: one warning for the sidecar.  An entry of an engine
    // without a revision is left to the checks of its engine, and the versions of the tool are not compared, since a
    // release that describes as the last did needs no new sidecar.
    private static int? FirstDescribedEarlier(Sidecar sidecar, bool unreleased)
    {
        for (var index = 0; index < sidecar.Queries.Count; index++)
        {
            var entry = sidecar.Queries[index];
            if (DescriberRevisions.Of(entry.Engine, unreleased) is { } current && entry.DescriberRevision < current)
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>
    /// What the message of <c>SQLSRC237</c> says is wrong.
    /// </summary>
    internal static string ReasonOf(SidecarError error) =>
        error.Kind switch
        {
            SidecarErrorKind.InvalidJson => "it is not one JSON object",
            SidecarErrorKind.MissingKey => $"'{error.Argument}' is missing",
            SidecarErrorKind.WrongType => $"'{error.Argument}' has a value of the wrong type",
            SidecarErrorKind.DuplicateKey => $"'{error.Argument}' is written twice",
            SidecarErrorKind.OrdinalMismatch => $"the ordinal {error.Argument} is not the position of its element",
            SidecarErrorKind.ColumnsWithoutRows => "it has columns for a query without rows",
            SidecarErrorKind.UnknownResultKind => $"'{error.Argument}' is not a result kind",
            _ => throw UnexpectedEnumValueException.Of(error.Kind),
        };
}
