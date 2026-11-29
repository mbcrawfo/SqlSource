using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis.Text;
using SqlSource.Diagnostics;
using SqlSource.Snapshot;
using SqlSource.Tool.Reporting;

namespace SqlSource.Tool.Describing;

/// <summary>
/// The step of <c>describe --check</c> that stands in the place of <see cref="SidecarStore" />: compares what was
/// described with the sidecars on the disk.  It reads nothing, changes nothing and reports nothing: each difference
/// is an <c>SQLSRC219</c> in what it returns.
/// </summary>
/// <remarks>
/// It works from each selected query's described entry and not from a file's target: under a filter, a file with a
/// query that was left out has none.  What it compares is within what <c>describe</c> with the same filters would
/// change, but plain <c>describe</c> skips a query whose hash and database are as they were.  So the help line of a
/// difference names the command that mends it: <c>describe --force</c> for what the database reports, an update of
/// the tool for a sidecar of a higher format version, and plain <c>describe</c> for the rest.
/// </remarks>
internal static class SidecarCheck
{
    private static readonly ContinuationLine Describe = new(
        "help",
        "run 'dotnet sqlsource describe' and commit the sidecars"
    );

    // The tool skips a query whose SQL is as it was, so only --force describes it again.
    private static readonly ContinuationLine DescribeAgain = new(
        "help",
        "run 'dotnet sqlsource describe --force' and commit the sidecars"
    );

    // The first help line of SQLSRC221, which a run that writes gives for the same sidecar.
    private static readonly ContinuationLine Update = new("help", "update the SqlSource.Tool package");

    // What differs, and the help that names the command which mends it: decided together.
    private sealed record Found(string Text, ContinuationLine Help);

    /// <summary>
    /// Compares each file, in the files' order, and sets <see cref="QueryWork.Differs" /> on each query that a
    /// difference was reported at, or at the whole of whose sidecar one was.
    /// </summary>
    /// <param name="files">The files, with every selected query that needs an entry described or failed.</param>
    /// <param name="outcomes">What <see cref="FileOutcomes" /> decided for the same files, in the same order.</param>
    /// <param name="leavesQueriesOut">
    /// Whether the run has <c>--database</c>, or <c>--project</c>, which leaves out a query that only a project it
    /// leaves out needs.  Then an entry for a query that is gone is reported only when the file's outcome is
    /// <see cref="FileAction.Write" />, whatever the entry's database: such a run drops such an entry only by writing
    /// its file, and a file it holds back keeps it.
    /// </param>
    public static ImmutableArray<FileCheck> Compare(
        ImmutableArray<FileWork> files,
        ImmutableArray<FileOutcome> outcomes,
        bool leavesQueriesOut
    ) => [.. files.Select((file, index) => Compare(file, outcomes[index], leavesQueriesOut))];

    private static FileCheck Compare(FileWork file, FileOutcome outcome, bool leavesQueriesOut)
    {
        var sql = file.File.Path;

        // The one difference this step does not decide: a sidecar is deleted only where FileOutcomes says so.
        if (outcome.Action == FileAction.Delete)
        {
            return Of(outcome, [AtSidecar(outcome.SidecarPath, sql, "no query of the file needs an entry", Describe)]);
        }

        var selected = file
            .Queries.Where(static query => query.Planned is { NeedsEntry: true, IsSelected: true })
            .ToList();
        var described = selected.Where(static query => query.State == QueryState.Described).ToList();

        // A file none of whose queries could be described is compared with nothing: its errors stand.
        if (described.Count == 0)
        {
            return new FileCheck(outcome, WasCompared: false, EquatableArray<ToolDiagnostic>.Empty);
        }

        // A check that cannot compare is not a check that passed: a described query means the sidecar was read.
        var onDisk =
            file.OnDisk
            ?? throw new InvalidOperationException(
                $"The sidecar of '{sql}' was not read, though a query was described."
            );

        if (onDisk.Sidecar is not { } sidecar)
        {
            // Once for the file: its queries are not reported one by one, and each that was described differs.
            foreach (var query in described)
            {
                query.Differs = true;
            }

            return Of(outcome, [WholeSidecar(onDisk, selected[0], sql)]);
        }

        // describe stops at such a sidecar unless --overwrite-newer is given, and --check names only the update, since
        // that is the fix for a tool that is behind.
        var newer = onDisk.NewerEntry is not null;
        var differences = new List<ToolDiagnostic>();
        foreach (var query in described)
        {
            if (DifferenceOf(query, sidecar) is { } found)
            {
                query.Differs = true;
                differences.Add(
                    ToolDiagnostic
                        .At(
                            ToolDiagnostics.SidecarOutOfDate,
                            query.Planned.Query.NameLocation,
                            query.Planned.Query.Name,
                            found.Text
                        )
                        .WithLines(newer ? Update : found.Help)
                );
            }
        }

        differences.AddRange(EntriesWithoutAQuery(file, outcome, onDisk, sidecar, leavesQueriesOut, newer));
        return Of(outcome, differences);
    }

    // No file where the sidecar would be, at the first selected query; or a file that is no sidecar of this format,
    // at the file.
    private static ToolDiagnostic WholeSidecar(SidecarOnDisk onDisk, QueryWork first, string sql)
    {
        if (!onDisk.Exists)
        {
            return ToolDiagnostic
                .At(
                    ToolDiagnostics.SidecarOutOfDate,
                    first.Planned.Query.NameLocation,
                    sql,
                    "the sidecar does not exist"
                )
                .WithLines(Describe);
        }

        if (onDisk.FormatVersion is not { } version)
        {
            return AtSidecar(onDisk.Path, sql, "the sidecar cannot be read", Describe);
        }

        // A lower version is written again by describe; a higher one is a newer tool's, which describe leaves alone.
        return AtSidecar(
            onDisk.Path,
            sql,
            string.Create(
                CultureInfo.InvariantCulture,
                $"the sidecar has format {version}, and this tool writes {SidecarFormat.Version}"
            ),
            version > SidecarFormat.Version ? Update : Describe
        );
    }

    // What differs for a query that was described, or null.
    private static Found? DifferenceOf(QueryWork query, Sidecar sidecar)
    {
        if (sidecar.Find(query.Planned.Query.Name) is not { } committed)
        {
            return new Found("the sidecar has no entry", Describe);
        }

        var described =
            query.Entry ?? throw new InvalidOperationException($"'{query.Planned.Query.Name}' has no entry.");
        return SidecarComparer.FindDifference(committed, described) is { } difference ? FoundOf(difference) : null;
    }

    // The hash, the engine and the database are the project's: the database says nothing of them, and describe
    // mends them.  Two hashes of 64 characters tell nobody anything.  The hash covers the engine, so a changed
    // engine is reported as a changed query, and the engine's text is reached only by a sidecar edited by hand: it
    // falls to the "Engine or Database" arm.  What the database says is skipped by describe while the query's SQL
    // is as it was, so it needs --force.
    private static Found FoundOf(SidecarDifference difference) =>
        difference.Path switch
        {
            SidecarKeys.Hash => new Found("the query has changed since it was described", Describe),
            SidecarKeys.Engine or SidecarKeys.Database => new Found(
                $"{difference.Path} is {difference.Committed}, and the project says {difference.Described}",
                Describe
            ),
            _ => new Found(
                $"{difference.Path} is {difference.Committed}, and the database says {difference.Described}",
                DescribeAgain
            ),
        };

    // An entry for a name that no query of the file has, or for a query that needs none: writing drops it.  Such an
    // entry is in no target, so a file that has one and is not held back is written.  A run with --database or
    // --project has a file held back by a query it left out, so it reports such an entry only for a file it writes.
    private static IEnumerable<ToolDiagnostic> EntriesWithoutAQuery(
        FileWork file,
        FileOutcome outcome,
        SidecarOnDisk onDisk,
        Sidecar sidecar,
        bool leavesQueriesOut,
        bool newer
    )
    {
        SourceText? text = null;
        foreach (var entry in sidecar.Queries)
        {
            var query = file.Queries.FirstOrDefault(candidate =>
                string.Equals(candidate.Planned.Query.Name, entry.Name, StringComparison.Ordinal)
            );
            if (query is { Planned.NeedsEntry: true })
            {
                continue;
            }

            if (leavesQueriesOut && outcome.Action != FileAction.Write)
            {
                continue;
            }

            text ??= SourceText.From(onDisk.Text ?? "");
            yield return ToolDiagnostic
                .At(
                    ToolDiagnostics.SidecarOutOfDate,
                    onDisk.Path,
                    text.Lines.GetLinePosition(entry.NameSpan.Start),
                    entry.Name,
                    query is null ? "the query is not in the file" : "the query needs no entry"
                )
                .WithLines(newer ? Update : Describe);
        }
    }

    private static ToolDiagnostic AtSidecar(string sidecarPath, string sql, string what, ContinuationLine help) =>
        ToolDiagnostic.AtFile(ToolDiagnostics.SidecarOutOfDate, sidecarPath, sql, what).WithLines(help);

    private static FileCheck Of(FileOutcome outcome, IEnumerable<ToolDiagnostic> differences) =>
        new(outcome, WasCompared: true, new EquatableArray<ToolDiagnostic>([.. differences]));
}
