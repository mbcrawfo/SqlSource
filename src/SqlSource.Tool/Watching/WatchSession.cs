using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.CommandLine;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SqlSource.Diagnostics;
using SqlSource.Tool.Describing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Logging;
using SqlSource.Tool.Projects;
using SqlSource.Tool.Reporting;

namespace SqlSource.Tool.Watching;

/// <summary>
/// A <c>describe --watch</c>: a pass, then another after each change to a file of the run, until it is stopped.
/// </summary>
/// <remarks>
/// <para>
/// A pass is a whole <c>describe</c> with a reporter of its own on the session's trace, so that an error of one pass
/// neither stops the next from deleting a sidecar nor ends the session.  It plans again from the manifests the session
/// keeps, and runs the manifest targets again only when a change asks for it, when the last evaluation reported an
/// error, or when a listed path that was deleted is still gone.
/// </para>
/// <para>
/// What a change asks is decided when it comes, by the <see cref="WatchSet" /> of the last evaluation, and a change
/// that asks nothing is dropped.  One that comes while the projects are evaluated is kept as it came, and read by the
/// sets before and after the evaluation once it ends.  A pass starts once <see cref="Debounce" /> has passed since the
/// last change it covers, by <see cref="ToolHost.Time" />, and a change that comes during a pass makes one more pass
/// after it.
/// </para>
/// <para>
/// The folders of the first set are watched before the first pass, and those of each evaluation's set as soon as it
/// ends, before the pass reads a file, so that no change of a pass is missed.  A folder of both sets keeps its watch,
/// unless a change removed the folder, and a folder of the set without a watch is tried again by each evaluation.  A
/// failure of a watch is reported by the loop, between the output of two passes.
/// </para>
/// </remarks>
internal sealed class WatchSession
{
    // ChangeDetectedMarker and WatchingMarker are a contract with users' editors: the manual's describe on save
    // (site/reference/describing.md#describe-on-save) quotes them, the VS Code task of site/guides/describe-on-save.md
    // reads them in its problem matcher, and EditorRecipeTests of tests/SqlSource.Repository.Tests/Watching/ holds the
    // two together.  Change them only with both.

    /// <summary>What the session writes to standard output before every pass after the first.</summary>
    internal const string ChangeDetectedMarker = Cli.LinePrefix + "change detected; describing";

    /// <summary>What the session writes to standard output after every pass.</summary>
    internal const string WatchingMarker = Cli.LinePrefix + "watching for changes; press Ctrl+C to stop";

    /// <summary>How long a pass waits after the last change it covers: an editor's save is several events.</summary>
    internal static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(300);

    /// <summary>The environment variable that makes the session poll its folders instead of watching them.</summary>
    internal const string PollingVariable = "DOTNET_USE_POLLING_FILE_WATCHER";

    // The digits of the Guid that ends the name of an evaluation's folder, as Guid.ToString("N") writes them.
    private const int ManifestFolderIdLength = 32;

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdef");

    private static readonly ContinuationLine PollInstead = new(
        "help",
        $"set {PollingVariable}=true to poll for changes instead"
    );

    private readonly RunUnit _unit;
    private readonly string _unitFolder;
    private readonly Usage _usage;
    private readonly ToolHost _host;
    private readonly Reporter _session;
    private readonly Action<LogValue> _counted;
    private readonly bool _overwriteNewer;

    // The .env file that each pass reads, or null when the run reads none, which every set the session makes watches.
    private readonly string? _envFile;

    // The changes that came since the last pass began, and what they ask, those that came during the evaluation under
    // way, null when there is none, which are read when it ends, and the failures that the loop has not reported yet.
    // Also the folders that have a watch, as the loop last opened them, and those of them whose folder a change
    // removed, whose watch the next evaluation closes.  Guarded by _gate, as _set is.  No watch is made or closed while
    // _gate is held: a watch's callbacks take it, and closing a watch may wait for a callback that is running.
    private readonly object _gate = new();
    private readonly HashSet<string> _gone = [with(RunProjects.PathComparer)];
    private readonly List<(WatchFailure Failure, bool Gone)> _failures = [];
    private readonly HashSet<string> _watched = [with(RunProjects.PathComparer)];
    private readonly HashSet<string> _stale = [with(RunProjects.PathComparer)];
    private int _changes;
    private WatchEffect _effect;
    private long _lastChange;
    private TaskCompletionSource _wake = NewWake();
    private WatchSet _set;
    private List<(FileChange Change, long At)>? _duringEvaluation;

    // Read and written by the loop alone: the watch of each folder, by its path, with a null watch for one that could
    // not start, which each evaluation tries again; and the failures reported, by folder and message.
    private readonly Dictionary<string, (bool Recursive, IDisposable? Watch)> _watches =
    [
        with(RunProjects.PathComparer),
    ];
    private readonly HashSet<(string Folder, string Message)> _reported = [];
    private ImmutableArray<ProjectManifest> _manifests = [];

    // The manifests of the projects that --project leaves out, for what they need of the files of the run.
    private ImmutableArray<ProjectManifest> _others = [];
    private bool _evaluationFailed = true;
    private int _pass;

    private WatchSession(
        RunUnit unit,
        Usage usage,
        ToolHost host,
        Reporter session,
        Action<LogValue> counted,
        bool overwriteNewer
    )
    {
        _unit = unit;
        _unitFolder = PlanSteps.UnitFolderOf(unit);
        _usage = usage;
        _host = host;
        _envFile = PlanSteps.EnvFileOf(usage, _unitFolder, host);
        _session = session;
        _counted = counted;
        _overwriteNewer = overwriteNewer;
        _set = WatchSet.Of(unit.Path, _unitFolder, _envFile, FoundProjects.None);
    }

    /// <summary>
    /// Runs the session on the unit: the first pass, then a pass after each change, until the token is cancelled.
    /// </summary>
    /// <param name="unit">The unit, which was found.</param>
    /// <param name="usage">The command line as <see cref="UsageCheck" /> read it, which narrows every pass.</param>
    /// <param name="parsed">
    /// The command line as System.CommandLine read it: <c>--force</c> forces the first pass.
    /// </param>
    /// <param name="context">
    /// What the session takes from outside, its watches and its clock included; the run's reporter, whose trace every
    /// pass shares; and the token that stops the pass under way and ends the session.
    /// </param>
    /// <param name="counted">Given the counts of each selected database after each pass.</param>
    /// <returns>Never: it ends by an <see cref="OperationCanceledException" /> of the token.</returns>
    internal static async Task RunAsync(
        RunUnit unit,
        Usage usage,
        ParseResult parsed,
        RunContext context,
        Action<LogValue> counted
    )
    {
        var watch = new WatchSession(
            unit,
            usage,
            context.Host,
            context.Reporter,
            counted,
            DescribeCommand.OverwriteNewerOf(parsed)
        );
        try
        {
            await watch.LoopAsync(DescribeCommand.ModeOf(parsed), context.CancellationToken);
        }
        finally
        {
            watch.CloseWatches();
        }
    }

    private async Task LoopAsync(RunMode firstMode, CancellationToken cancellationToken)
    {
        // Before the first pass reads a file, so that a change made during it makes one more pass.
        Watch(_set);
        await PassAsync(0, evaluate: true, firstMode, cancellationToken);
        ReportFailures();
        while (!cancellationToken.IsCancellationRequested)
        {
            // The wait begins before the marker, so that whoever reads the marker sees the wait for a change that came
            // during the pass.
            var next = NextChangesAsync(cancellationToken);
            await _host.Out.WriteLineAsync(WatchingMarker);
            var changes = await next;

            ReportFailures();
            await _host.Out.WriteLineAsync(ChangeDetectedMarker);
            var evaluate =
                changes.Effect == WatchEffect.Evaluate
                || _evaluationFailed
                || changes.Gone.Any(static path => !File.Exists(path));
            await PassAsync(changes.Count, evaluate, RunMode.Describe, cancellationToken);
            ReportFailures();
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    // One pass, with a reporter of its own.  An exception is the pass's error, as Cli.RunCommandAsync makes it of a
    // run's, and the session goes on; a cancellation ends the session.
    private async Task PassAsync(int changes, bool evaluate, RunMode mode, CancellationToken cancellationToken)
    {
        var pass = ++_pass;
        var reporter = new Reporter(_host.Error, _session.Trace);
        var context = new RunContext(_host, reporter, cancellationToken);
        var started = _host.Time.GetTimestamp();
        RunEvents.PassStarted(_session.Trace, pass, changes, evaluate);
        try
        {
            if (evaluate)
            {
                await EvaluateAsync(context);
            }

            if (await PlanSteps.PlanFromAsync(_unit, _manifests, _others, _usage, context) is { } plan)
            {
                await DescribeCommand.DescribePlanAsync(plan, _usage, _unit, mode, _overwriteNewer, context, _counted);
            }
        }
        catch (DescriberFaultException fault)
        {
            // The error of an exception that a describer threw, already without the connection's value.
            reporter.Report(fault.Diagnostic);
        }
        catch (Exception exception)
            when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            reporter.Report(UnexpectedFailure.Of(exception, _host.GetEnvironmentVariable));
        }

        var durationMs = (long)_host.Time.GetElapsedTime(started).TotalMilliseconds;
        RunEvents.PassEnded(_session.Trace, pass, reporter.Count, durationMs);
    }

    // Runs the manifest targets again, and keeps what they gave: the manifests, the set that the changes are read by,
    // and whether the evaluation reported an error, which makes the next pass evaluate again.  Then watches the folders
    // of the new set, before the pass reads a file.  The context is the pass's, with its reporter.
    private async Task EvaluateAsync(RunContext pass)
    {
        _evaluationFailed = true;
        var errors = pass.Reporter.Count;
        lock (_gate)
        {
            _duringEvaluation = [];
        }

        WatchSet? set = null;
        try
        {
            var found = await PlanSteps.FindManifestsAsync(_unit, _usage, pass, readsOthers: true);
            _manifests = found.Manifests;
            _others = found.Others;
            _evaluationFailed = pass.Reporter.Count > errors;
            set = WatchSet.Of(_unit.Path, _unitFolder, _envFile, found);
        }
        finally
        {
            // A change during the evaluation may be of what it read or of what it gives, so it asks as much as the
            // larger of the two sets says.  An evaluation that threw leaves the set as it was.
            lock (_gate)
            {
                var before = _set;
                _set = set ?? before;
                foreach (var (change, at) in _duringEvaluation)
                {
                    KeepIfItAsks(change, at, before);
                }

                _duringEvaluation = null;
            }
        }

        Watch(set);
    }

    // Waits for the changes of the next pass: until a change comes, then until Debounce has passed since the last
    // one.  Everything up to its first wait runs before it returns, so a change that is pending has its timer then.
    private async Task<Changes> NextChangesAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task? wake = null;
            long last;
            lock (_gate)
            {
                if (_changes == 0)
                {
                    _wake = NewWake();
                    wake = _wake.Task;
                }

                last = _lastChange;
            }

            if (wake is not null)
            {
                await wake.WaitAsync(cancellationToken);
                continue;
            }

            var remaining = Debounce - _host.Time.GetElapsedTime(last);
            if (remaining > TimeSpan.Zero)
            {
                // The rest runs where the timer fired, which under a test is the thread that moves the clock: the wait
                // that follows is made at the time the clock stands at, before it moves on.
                await Task.Delay(remaining, _host.Time, cancellationToken).ConfigureAwait(false);
                continue;
            }

            lock (_gate)
            {
                // A change that came since the look at the clock moves the pass on again.
                if (_lastChange != last)
                {
                    continue;
                }

                var changes = new Changes(_changes, _effect, [.. _gone]);
                _changes = 0;
                _effect = WatchEffect.None;
                _gone.Clear();
                return changes;
            }
        }
    }

    // What a watch tells of a change: kept, with what it asks, when it asks something.  One in a folder where an
    // evaluation writes its manifests is the tool's own, and dropped.  One that comes during an evaluation is
    // kept as it came until the evaluation ends.
    private void Changed(FileChange change)
    {
        if (IsManifestFolder(change.Path) && (change.OldPath is null || IsManifestFolder(change.OldPath)))
        {
            return;
        }

        lock (_gate)
        {
            var at = _host.Time.GetTimestamp();
            if (_duringEvaluation is { } held)
            {
                held.Add((change, at));
                return;
            }

            KeepIfItAsks(change, at, _set);
        }
    }

    // Keeps the change, which came at the time given, with what it asks by the current set and by the one given, when
    // it asks something.  Under _gate.
    private void KeepIfItAsks(FileChange change, long at, WatchSet other)
    {
        var effect = _set.Classify(change);
        var gone = _set.Gone(change);
        if (!ReferenceEquals(other, _set))
        {
            var effectBefore = other.Classify(change);
            effect = effectBefore > effect ? effectBefore : effect;
            gone = [.. gone.Union(other.Gone(change), RunProjects.PathComparer)];
        }

        if (ChangesAWatchedFolder(change, other))
        {
            effect = WatchEffect.Evaluate;
        }

        if (effect == WatchEffect.None && gone.IsEmpty)
        {
            return;
        }

        _gone.UnionWith(gone);
        Keep(effect, at);
    }

    // True for a change that the watches of the set must follow, which the next evaluation does.  A folder with a
    // watch, or one above it, deleted or renamed away: a watch does not follow its folder, and on Linux it goes deaf
    // without a word, so it is marked stale, and the evaluation closes it and watches the folder again when it is back.
    // A folder of either set without a watch created or renamed to: it did not exist, or its watch could not start,
    // when the set was watched.  Each folder above a folder of a set, up to the root of its repository, is a folder of
    // the set too, so the creation of the topmost new folder is the one a watch sees, a poller of a folder alone
    // included, which lists the folders in it.  Under _gate.
    private bool ChangesAWatchedFolder(FileChange change, WatchSet other)
    {
        var removed = change.Kind switch
        {
            FileChangeKind.Deleted => change.Path,
            FileChangeKind.Renamed => change.OldPath,
            FileChangeKind.Changed or FileChangeKind.Created => null,
            _ => throw UnexpectedEnumValueException.Of(change.Kind),
        };
        var stale = removed is null
            ? []
            : _watched.Where(folder => IsAtOrBelow(folder, Path.TrimEndingDirectorySeparator(removed))).ToList();
        _stale.UnionWith(stale);

        var created = change.Kind is FileChangeKind.Created or FileChangeKind.Renamed
            ? Path.TrimEndingDirectorySeparator(change.Path)
            : null;
        return stale.Count > 0
            || (
                created is not null
                && _set.Folders.Concat(other.Folders)
                    .Any(entry =>
                        !_watched.Contains(entry.Folder) && RunProjects.PathComparer.Equals(entry.Folder, created)
                    )
            );
    }

    private static bool IsAtOrBelow(string path, string folder) =>
        RunProjects.PathComparer.Equals(path, folder)
        || (
            path.Length > folder.Length + 1
            && path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
            && path[folder.Length] is var separator
            && (separator == Path.DirectorySeparatorChar || separator == Path.AltDirectorySeparatorChar)
        );

    // True for a folder that an evaluation makes in ToolHost.TempDirectory, <prefix><32 digits of a Guid>, and for a
    // path below it.  Not for anything else of that folder, which may hold a user's project, as /tmp does.
    private bool IsManifestFolder(string path)
    {
        var temporary = Path.TrimEndingDirectorySeparator(_host.TempDirectory) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(temporary, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var name = path.AsSpan(temporary.Length);
        var end = name.IndexOfAny(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        name = end < 0 ? name : name[..end];
        return name.Length == ProjectEvaluator.ManifestFolderPrefix.Length + ManifestFolderIdLength
            && name.StartsWith(ProjectEvaluator.ManifestFolderPrefix, StringComparison.Ordinal)
            && name[ProjectEvaluator.ManifestFolderPrefix.Length..].IndexOfAnyExcept(HexDigits) < 0;
    }

    // What a watch tells of its failure, a lost batch of events included, and what a watch that cannot start is: the
    // folder may have changed unseen, so the next pass evaluates.  A lost batch of events is not reported.  Any other
    // failure is kept for the loop to report, so that it is not written in the middle of a pass's output, with whether
    // its folder was gone when it came, which SeenFromAbove reads.
    private void Failed(WatchFailure failure) => Failed(failure, evaluate: true);

    // As above, but a watch that could not start again, when it is tried again, asks nothing: the evaluation that tried
    // it would otherwise start another, which would try it again, without end.
    private void Failed(WatchFailure failure, bool evaluate)
    {
        // Before the lock, which a look at the disk need not hold up.
        var gone = !failure.Overflow && !Directory.Exists(failure.Folder);
        lock (_gate)
        {
            if (evaluate)
            {
                Keep(WatchEffect.Evaluate, _host.Time.GetTimestamp());
            }

            if (!failure.Overflow)
            {
                _failures.Add((failure, gone));
            }
        }
    }

    // Reports the failures kept since the last call, after the pass during which they came, or before the next pass
    // when none ran: each once for each folder and message of the session, since a limit of the system raises the same
    // error again and again.
    private void ReportFailures()
    {
        (WatchFailure Failure, bool Gone)[] failures;
        lock (_gate)
        {
            failures = [.. _failures];
            _failures.Clear();
        }

        // A watch that polls already does what the help line says.
        ContinuationLine[] help = PollsForChanges() ? [] : [PollInstead];

        // Where adds each to what was reported as it goes, so a failure twice in one batch is reported once.
        foreach (
            var (failure, _) in failures.Where(entry =>
                !SeenFromAbove(entry.Failure, entry.Gone)
                && _reported.Add((entry.Failure.Folder, entry.Failure.Message))
            )
        )
        {
            _session.Report(
                ToolDiagnostic.ForFile(ToolDiagnostics.WatchFailed, failure.Folder, failure.Message).WithLines(help)
            );
        }
    }

    // True for the failure of a folder that was gone when the failure came, whose nearest folder above that is there
    // now has a watch of its own alone: that watch lists every folder in it, so it sees the topmost folder deleted,
    // which asks what it must, and the failure is no error of its own, though the folder may be back by now.  It is a
    // poller's failed listing of its folder, or on macOS the error of the system's watch of a deleted folder; on Linux
    // that watch says nothing.  Its order with the deletion is not known, since each poller lists on a timer of its
    // own and the evaluation that the deletion starts closes the watches below, so the disk decides, as it stood when
    // the failure came for the folder and as it stands now for the folders above.  A folder that was there but could
    // not be read, or one with no such watch above it, is still reported.  On the loop, which alone reads _watches.
    private bool SeenFromAbove(WatchFailure failure, bool gone)
    {
        if (!gone)
        {
            return false;
        }

        var above = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(failure.Folder));
        while (above is not null && !Directory.Exists(above))
        {
            above = Path.GetDirectoryName(above);
        }

        return above is not null
            && _watches.TryGetValue(above, out var watch)
            && watch is { Recursive: false, Watch: not null };
    }

    // Under _gate.  A change held through an evaluation keeps the time it came, which may be before the last one kept.
    private void Keep(WatchEffect effect, long at)
    {
        _changes++;
        _effect = effect > _effect ? effect : _effect;
        _lastChange = Math.Max(_lastChange, at);
        _ = _wake.TrySetResult();
    }

    // Closes each stale watch, watches each folder of the set that has no watch, or whose watch could not start, then
    // stops the watch of each folder that the set no longer holds, so that a folder of both is watched throughout.  A
    // folder that does not exist is skipped, and tried again by the next set.  Nothing for no set.
    private void Watch(WatchSet? set)
    {
        if (set is null)
        {
            return;
        }

        var dead = new List<IDisposable>();
        lock (_gate)
        {
            foreach (var folder in _stale)
            {
                if (_watches.Remove(folder, out var stale) && stale.Watch is { } watch)
                {
                    dead.Add(watch);
                }
            }

            _stale.Clear();
        }

        // After the lock: closing a watch may wait for a callback of it, which may wait for the lock.
        foreach (var watch in dead)
        {
            watch.Dispose();
        }

        var poll = PollsForChanges();
        var opened = new List<(string Folder, bool Recursive, IDisposable? Watch)>();
        foreach (var (folder, recursive) in set.Folders)
        {
            var known = _watches.TryGetValue(folder, out var open);
            if ((known && open.Recursive == recursive && open.Watch is not null) || !Directory.Exists(folder))
            {
                continue;
            }

            // A watch that could not start is tried again by each evaluation.
            var again = known && open.Watch is null;
            IDisposable? watch = null;
            try
            {
                watch = _host.Watch(new WatchRequest(folder, recursive, Poll: poll, Changed, Failed));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                Failed(new WatchFailure(folder, Overflow: false, exception.Message), evaluate: !again);
            }

            opened.Add((folder, recursive, watch));
        }

        var held = set.Folders.Select(static entry => entry.Folder).ToHashSet(RunProjects.PathComparer);
        foreach (var (folder, open) in _watches.ToList())
        {
            if (!held.Contains(folder) || opened.Exists(entry => RunProjects.PathComparer.Equals(entry.Folder, folder)))
            {
                open.Watch?.Dispose();
                _ = _watches.Remove(folder);
            }
        }

        foreach (var (folder, recursive, watch) in opened)
        {
            _watches[folder] = (recursive, watch);
        }

        lock (_gate)
        {
            _watched.Clear();
            _watched.UnionWith(_watches.Where(entry => entry.Value.Watch is not null).Select(entry => entry.Key));
        }
    }

    // True or 1, whatever the case, as the variable of .NET's own watchers is read.
    private bool PollsForChanges() =>
        _host.GetEnvironmentVariable(PollingVariable) is { } value
        && (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value == "1");

    private void CloseWatches()
    {
        foreach (var (_, watch) in _watches.Values)
        {
            watch?.Dispose();
        }

        _watches.Clear();
    }

    private static TaskCompletionSource NewWake() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // The changes that one pass covers.
    private sealed record Changes(int Count, WatchEffect Effect, ImmutableArray<string> Gone);
}
