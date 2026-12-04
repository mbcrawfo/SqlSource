using System;
using System.Collections.Immutable;
using System.Linq;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Planning;
using SqlSource.Tool.Reporting;

namespace SqlSource.Tool.Describing;

/// <summary>
/// Step 4 of a run: gives each file its outcome, with its target.  It changes nothing on the disk.
/// </summary>
internal static class FileOutcomes
{
    /// <summary>
    /// Decides for each file, in the files' order.
    /// </summary>
    /// <param name="files">The files, with every query described, kept, failed or left out.</param>
    /// <param name="mayDelete">
    /// Whether the run may delete a sidecar, which <see cref="DescribeRun" /> decides.  A run with
    /// <c>--project</c>, <c>--database</c> or a <c>.sql</c> path may not: a run on a part does not know what the
    /// rest needs of a file.  Nor may a run that has reported an error before this step: the plan drops a setting
    /// it cannot read and a claim it cannot read, so a file can look as if it needs no entry only because of the
    /// error.  Nor may an offline run, as a run that reported <c>SQLSRC213</c> would not.
    /// </param>
    /// <param name="overwriteNewer">
    /// Whether <c>--overwrite-newer</c> was given.  Without it a sidecar with an entry of a higher revision is left
    /// as it is, as one of a higher format is, and with it such a sidecar may be deleted.
    /// </param>
    /// <param name="read">
    /// Reads the sidecar beside a <c>.sql</c> file, given the file's path and whether its engine is one the switch of
    /// the unreleased engines holds, past the plan's gate, as <see cref="SidecarOnDisk.Read" /> takes them.  A sidecar
    /// is deleted only when there is one and it is not a newer tool's, one of a higher format version or with an entry
    /// of a higher revision: that is left as it is, and nothing is reported of it, unless
    /// <paramref name="overwriteNewer" /> is given, and then it is deleted as any other.  One that the system will not
    /// let the tool open is left too, and its outcome holds the <c>SQLSRC218</c> that says so.
    /// </param>
    public static ImmutableArray<FileOutcome> Decide(
        ImmutableArray<FileWork> files,
        bool mayDelete,
        bool overwriteNewer,
        Func<string, bool, SidecarOnDisk> read
    ) => [.. files.Select(file => Decide(file, mayDelete, overwriteNewer, read))];

    private static FileOutcome Decide(
        FileWork file,
        bool mayDelete,
        bool overwriteNewer,
        Func<string, bool, SidecarOnDisk> read
    )
    {
        var path = SidecarFormat.PathFor(file.File.Path);
        if (file.File.State != PlannedFileState.Ready)
        {
            return Of(file, path, FileAction.None);
        }

        var needing = file.Queries.Where(static query => query.Planned.NeedsEntry).ToList();
        if (needing.Count == 0)
        {
            // A sidecar that would be empty.
            var stale = mayDelete
                ? read(file.File.Path, SqlDescribableDialects.GateOf(file.File.DialectChoice.Dialect).On)
                : null;
            if (stale?.OpenFailure is { } reason)
            {
                // What cannot be opened cannot be told from a newer tool's file, so it stays, and the user is told.
                return Of(file, path, FileAction.Unreadable) with
                {
                    Failure = ToolDiagnostic.NotChanged(path, "read", reason),
                };
            }

            // A newer tool's file is left, unless the run was told to write over it.
            var deletes =
                stale is { Text: not null } && (overwriteNewer || stale is { NewerFormat: null, NewerEntry: null });
            return Of(file, path, deletes ? FileAction.Delete : FileAction.None);
        }

        if (!needing.Exists(static query => query.Planned.IsSelected))
        {
            return Of(file, path, FileAction.None);
        }

        if (needing.Exists(static query => query.State == QueryState.ToDescribe))
        {
            throw new InvalidOperationException($"A query of '{file.File.Path}' is still to be described.");
        }

        var heldBackBy = needing
            .Where(static query => query.State is QueryState.Failed or QueryState.LeftOut)
            .Select(static query => new HeldBackQuery(query.Planned.Query.Name, query.State == QueryState.Failed))
            .ToImmutableArray();
        if (!heldBackBy.IsEmpty)
        {
            return new FileOutcome(
                file.File,
                path,
                FileAction.HeldBack,
                Target: null,
                Text: null,
                new EquatableArray<HeldBackQuery>(heldBackBy),
                needing.Exists(static query => query.State == QueryState.Described)
            );
        }

        // Every query that needs an entry was described or has a current one.  An entry on the disk for a query
        // that is gone, or that needs none, is in no target, so writing drops it.
        var hasDescribed = needing.Exists(static query => query.State == QueryState.Described);
        var entries = new EquatableArray<SidecarEntry>([
            .. needing.Select(static query =>
                query.Entry ?? throw new InvalidOperationException($"'{query.Planned.Query.Name}' has no entry.")
            ),
        ]);

        // An update of the tool alone writes nothing: a file in which no entry was described again, and that holds
        // the entries it needs and no other, is as it is, though the writer would give it another toolVersion or a
        // key that its old version lacked.
        if (
            !hasDescribed
            && file.OnDisk is { Sidecar: { } kept, Text: { } diskText }
            && kept.Queries.Select(static entry => entry.Name)
                .SequenceEqual(entries.Select(static entry => entry.Name), StringComparer.Ordinal)
        )
        {
            return new FileOutcome(
                file.File,
                path,
                FileAction.Unchanged,
                kept,
                diskText,
                EquatableArray<HeldBackQuery>.Empty,
                HasDescribed: false
            );
        }

        var target = new Sidecar(SidecarFormat.Version, PackageVersion.Prefix, entries);
        var text = SidecarWriter.Write(target);
        return new FileOutcome(
            file.File,
            path,
            file.OnDisk?.Text is { } onDisk && SameText(onDisk, text) ? FileAction.Unchanged : FileAction.Write,
            target,
            text,
            EquatableArray<HeldBackQuery>.Empty,
            hasDescribed
        );
    }

    private static FileOutcome Of(FileWork file, string path, FileAction action) =>
        new(
            file.File,
            path,
            action,
            Target: null,
            Text: null,
            EquatableArray<HeldBackQuery>.Empty,
            HasDescribed: false
        );

    // A checkout may give the file other line endings than the writer's.
    private static bool SameText(string onDisk, string written) =>
        string.Equals(onDisk.Replace("\r\n", "\n", StringComparison.Ordinal), written, StringComparison.Ordinal);
}
