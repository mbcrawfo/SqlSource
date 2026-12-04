using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SqlSource.Repository;
using SqlSource.Snapshot;
using SqlSource.Testing;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Planning;
using SqlSource.Tool.Reporting;
using SqlSource.Tool.Watching;
using Xunit;

namespace SqlSource.Tool.Testing;

// Runs the whole command in process, as Cli.Run does, with a host of the test's own: writers that are strings, a
// working directory that is a temporary folder, and an environment that is a dictionary.  A run made by Real runs on
// the real host instead.
internal sealed class CliRun : IDisposable
{
    private readonly string? _realWorkingDirectory;

    public TempFolder Folder { get; } = new();

    // The environment of the run.  A real run does not read it: it has the test process's own.
    public Dictionary<string, string> Environment { get; } = [];

    // Answers every "dotnet msbuild" of the run.  A project it was told nothing about uses SqlSource.  A real run
    // does not use it: it starts the real "dotnet".
    public FakeProcessRunner Processes { get; } = new();

    // The describers of the run.  None unless a test adds one, where the released tool has those of
    // ToolHost.CreateDescribers.
    public List<IQueryDescriber> Describers { get; } = [];

    // Set for a run with the describers of the released tool, ToolHost.CreateDescribers, in place of Describers.
    public bool ReleasedDescribers { get; set; }

    public CliRun()
        : this(null) { }

    private CliRun(string? realWorkingDirectory)
    {
        _realWorkingDirectory = realWorkingDirectory;
        Exchange = new CapturingExchange(LiveExchange.Instance, Capture);
    }

    // A run on the real host: the working directory is the one given, "dotnet msbuild" is the real one and the
    // environment is the test process's, as the command line runs.  The tool's own tests fake MSBuild, which the
    // end-to-end tests exist not to do.
    public static CliRun Real(string workingDirectory) => new(workingDirectory);

    // A real run in the repository's root, which a test may start the tool in but never read through.
    public static CliRun Real(RepositoryWorkingFolder folder) => new(folder.Path);

    // What every describer of the run asked and was answered.  The engine is a name only: a run may have several.
    public DescribeCapture Capture { get; } = new(SidecarValues.Engine.Postgres);

    // Every database of the run calls through this one, which asks the describer and keeps the call.
    public CapturingExchange Exchange { get; }

    // Gives the exchange of each database of the run, by its name, in place of Exchange: one that a capture answers,
    // for a run of a real describer with no database.
    public Func<string, IDescribeExchange>? Exchanges { get; set; }

    // The clock of the run.  A clock that stands still, unless a test brings one it can move, or the machine's.
    public TimeProvider Time { get; set; } = new TestClock();

    // Makes or empties the files the tool writes, as the log.  The host's own unless a test brings one, for a file
    // that fails.
    public Func<string, Stream>? CreateFile { get; set; }

    // Reads the text files the tool reads, as a ".env".  The host's own unless a test brings one, for a file that
    // cannot be read.
    public Func<string, string?>? ReadTextFile { get; set; }

    // Starts the watches of a "--watch" run.  The host's own unless a test brings one, for a watch it raises changes
    // through.
    public Func<WatchRequest, IDisposable>? Watch { get; set; }

    // Set to stand in for standard output, for a test of a writer that fails.
    public TextWriter? Out { get; set; }

    public Task<CliResult> RunAsync(params string[] args) => InvokeAsync(args, TestContext.Current.CancellationToken);

    // A run that the test ends itself.
    public Task<CliResult> RunAsync(CancellationToken cancellationToken, params string[] args) =>
        InvokeAsync(args, cancellationToken);

    // A run that goes on while the test reads what it writes, and ends when the token is cancelled or the command
    // ends by itself: a "describe --watch".
    public RunningCli Start(CancellationToken cancellationToken, params string[] args)
    {
        var output = new SharedWriter();
        var error = new SharedWriter();
        var host = CreateHost(output, error);
        var ended = Task.Run(
            async () =>
            {
                var exitCode = await Cli.RunAsync(args, host, cancellationToken);
                return new CliResult(exitCode, output.ToString(), error.ToString());
            },
            CancellationToken.None
        );
        return new RunningCli(output, error, ended);
    }

    public async Task<CliResult> RunCancelledAsync(params string[] args)
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        return await InvokeAsync(args, cancelled.Token);
    }

    public void Dispose() => Folder.Dispose();

    // The plan that "describe" builds for a command line, with what it wrote.  Nothing a run prints says what it
    // selected, so a test of that reads the plan.
    public async Task<(RunPlan? Plan, CliResult Result)> PlanAsync(params string[] args)
    {
        using var output = NewWriter();
        using var error = NewWriter();
        var host = CreateHost(output, error);
        var reporter = new Reporter(host.Error);
        var usage = UsageCheck.Check(Cli.BuildCommands(), args).WithPathsJudgedFrom(host.WorkingDirectory);

        var plan = await PlanSteps.PlanAsync(
            usage,
            new RunContext(host, reporter, TestContext.Current.CancellationToken)
        );

        return (plan, new CliResult(reporter.Count > 0 ? 1 : 0, output.ToString(), error.ToString()));
    }

    private async Task<CliResult> InvokeAsync(string[] args, CancellationToken cancellationToken)
    {
        using var output = NewWriter();
        using var error = NewWriter();

        var exitCode = await Cli.RunAsync(args, CreateHost(output, error), cancellationToken);

        return new CliResult(exitCode, output.ToString(), error.ToString());
    }

    private static StringWriter NewWriter() => new(CultureInfo.InvariantCulture) { NewLine = "\n" };

    private ToolHost CreateHost(TextWriter output, TextWriter error)
    {
        var host = _realWorkingDirectory is null
            ? Hosts.Create(Folder.Path, Processes, Folder.CreateFolder("tmp"), environment: Environment)
            : Hosts.Real(_realWorkingDirectory, Folder.CreateFolder("tmp"));
        return host with
        {
            Out = Out ?? output,
            Error = error,
            Describers = ReleasedDescribers ? ToolHost.CreateDescribers() : new DescriberRegistry(Describers),
            Exchange = Exchanges ?? (_ => Exchange),
            Time = Time,
            CreateFile = CreateFile ?? ToolHost.NewFile,
            ReadTextFile = ReadTextFile ?? host.ReadTextFile,
            Watch = Watch ?? host.Watch,
        };
    }
}
