using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using SqlSource.Diagnostics;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Planning;
using SqlSource.Tool.Reporting;

namespace SqlSource.Tool.Describing;

/// <summary>
/// Steps 1 and 2 of a run: reads the sidecars that are there, and says of each query what the run does with it.
/// </summary>
internal static class RunDecisions
{
    /// <summary>
    /// Decides for every query of the plan.  A sidecar is read only for a file that is ready and has a selected
    /// query that needs an entry: a filter narrows what a run reads as well as what it changes.
    /// </summary>
    /// <param name="plan">The plan of the run.</param>
    /// <param name="mode">
    /// Under <see cref="RunMode.Force" /> and <see cref="RunMode.Check" /> a selected query is described though its
    /// entry is current.  Under <see cref="RunMode.Check" />, which writes nothing, a sidecar of a newer tool is no
    /// error, and the queries of its file are described as any other: the comparison reports the file as a
    /// difference.
    /// </param>
    /// <param name="overwriteNewer">
    /// Whether <c>--overwrite-newer</c> was given: a sidecar of a higher format, or with an entry of a higher
    /// revision, is no error, and its queries are described as any other, so that the file is written by this tool.
    /// </param>
    /// <param name="errors">
    /// Gains <c>SQLSRC221</c> for each sidecar of a newer tool, in a run that writes and has no
    /// <paramref name="overwriteNewer" />.
    /// </param>
    public static ImmutableArray<FileWork> Decide(
        RunPlan plan,
        RunMode mode,
        bool overwriteNewer,
        ICollection<ToolDiagnostic> errors
    )
    {
        var force = mode != RunMode.Describe;
        var check = mode == RunMode.Check;
        var files = ImmutableArray.CreateBuilder<FileWork>(plan.Files.Count);
        foreach (var file in plan.Files)
        {
            var ready = file.State == PlannedFileState.Ready;
            // A Ready file passed the plan's gate, so the switch as its dialect saw it decides its entries' revisions.
            var unreleased = SqlDescribableDialects.GateOf(file.DialectChoice.Dialect).On;
            var onDisk =
                ready && file.Queries.Any(static query => query.NeedsEntry && query.IsSelected)
                    ? SidecarOnDisk.Read(file.Path, unreleased)
                    : null;
            var why = !check && !overwriteNewer && onDisk is not null ? WhyNewer(onDisk) : null;
            if (why is not null && onDisk is not null)
            {
                errors.Add(
                    ToolDiagnostic
                        .ForFile(ToolDiagnostics.SidecarOfNewerTool, onDisk.Path, why)
                        .WithLines(
                            new ContinuationLine("help", "update the SqlSource.Tool package"),
                            new ContinuationLine(
                                "help",
                                "or run 'dotnet sqlsource describe --overwrite-newer' to write it with this tool"
                            )
                        )
                );
            }

            // Only a run that writes must leave a newer tool's file alone, unless it was told to write over it.
            var newerFails = why is not null;
            files.Add(
                new FileWork(
                    file,
                    onDisk,
                    [
                        .. file.Queries.Select(query =>
                            Decide(query, file.DialectChoice, ready, onDisk, force, newerFails, unreleased)
                        ),
                    ]
                )
            );
        }

        return files.MoveToImmutable();
    }

    // What makes the sidecar a newer tool's, as SQLSRC221 says it; null when nothing does.
    private static string? WhyNewer(SidecarOnDisk onDisk)
    {
        if (onDisk.NewerFormat is { } format)
        {
            return $"it has format {format.ToString(CultureInfo.InvariantCulture)}, and this tool writes format "
                + SidecarFormat.Version.ToString(CultureInfo.InvariantCulture);
        }

        return onDisk.NewerEntry is { } entry
            ? $"the entry of '{entry.Name}' was described by sqlsource {entry.ToolVersion}, which describes "
                + $"{entry.Engine} queries differently"
            : null;
    }

    /// <summary>
    /// The selected databases: those of the plan that have a selected query that needs an entry, in the plan's
    /// order.  A query that the plan could not describe counts, as it does in the summary.
    /// </summary>
    public static ImmutableArray<PlannedDatabase> SelectedDatabases(RunPlan plan) =>
        DatabasesOf(plan, static (_, _) => true);

    /// <summary>
    /// The selected databases that can be described: those with a selected query that needs an entry and that the
    /// plan did not fail, in the plan's order.  <c>SQLSOURCE_CONNECTION</c> is for a run with one of these: a
    /// database that only a file with an error of the plan gives the run is none the variable could be meant for.
    /// </summary>
    public static ImmutableArray<PlannedDatabase> DescribableDatabases(RunPlan plan) =>
        DatabasesOf(
            plan,
            static (file, query) => file.State == PlannedFileState.Ready && query.Problems == QueryProblems.None
        );

    private static ImmutableArray<PlannedDatabase> DatabasesOf(
        RunPlan plan,
        Func<PlannedFile, PlannedQuery, bool> counts
    )
    {
        var names = new HashSet<string>(DatabaseName.Comparer);
        foreach (var file in plan.Files)
        {
            foreach (var query in file.Queries)
            {
                if (query is { NeedsEntry: true, IsSelected: true, Database: { } database } && counts(file, query))
                {
                    _ = names.Add(database);
                }
            }
        }

        return [.. plan.Databases.Where(database => names.Contains(database.Name))];
    }

    // The rows of the table under "deciding" in docs/architecture/tool.md, in its order.
    private static QueryWork Decide(
        PlannedQuery query,
        SqlDialectChoice dialectChoice,
        bool ready,
        SidecarOnDisk? onDisk,
        bool force,
        bool newerFails,
        bool unreleased
    )
    {
        if (!query.NeedsEntry)
        {
            return new QueryWork(query, dialectChoice, QueryState.NotNeeded);
        }

        // A file that is not ready has the plan's error, and a sidecar of a newer tool has SQLSRC221.
        if (!ready || query.Problems != QueryProblems.None || (query.IsSelected && newerFails))
        {
            return new QueryWork(query, dialectChoice, QueryState.Failed);
        }

        if (query.IsSelected && force)
        {
            return new QueryWork(query, dialectChoice, QueryState.ToDescribe);
        }

        if (
            query is { Hash: { } hash, Database: { } database }
            && onDisk?.Sidecar?.Find(query.Query.Name) is { } entry
            && entry.IsCurrentFor(hash, database, unreleased)
        )
        {
            return new QueryWork(query, dialectChoice, QueryState.Skipped, entry);
        }

        return new QueryWork(query, dialectChoice, query.IsSelected ? QueryState.ToDescribe : QueryState.LeftOut);
    }
}
