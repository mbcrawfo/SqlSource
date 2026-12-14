using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool.Bundles;
using SqlSource.Tool.Describing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Logging;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// What replay prints of the recorded cases of MySQL's family: the lines of the events that MySqlFamilyEvents.Decisions
// names, and no other.
public sealed class MySqlFamilyDecisionsTests
{
    // The names that one engine's flavour alone can write, by the engine.  A name of Decisions that is in none is
    // written by both.
    private static readonly Dictionary<string, string> OnlyOn = [];

    // Every recorded case of the engine, replayed as a run replays it, with the lines it prints.  The describer is
    // given the log a run gives it: the engine in front of each event's name, over the lines of replay.
    private static async Task<IReadOnlyList<(string Case, IReadOnlyList<string> Lines)>> ReplayAsync(string engine)
    {
        List<(string, IReadOnlyList<string>)> replayed = [];
        foreach (var fixture in FixtureCases.Of(engine))
        {
            using var output = new StringWriter();
            var lines = new ReplayLines(NullRunLog.Instance, output, false, engine, MySqlFamilyEvents.Decisions);
            var log = new SessionRunLog(lines, new ConnectionSecret(FixtureReplay.Connection), engine + ".");

            _ = await FixtureReplay.DescribeAsync(
                fixture,
                _ => new Logging(new MySqlFamilyDescriber(MySqlFamilyScript.FlavourOf(engine).Dialect), log)
            );

            replayed.Add(
                (
                    fixture.Name,
                    output
                        .ToString()
                        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                )
            );
        }

        return replayed;
    }

    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task Replay_EveryRecordedCase_PrintsOnlyTheDecisions(string engine)
    {
        var replayed = await ReplayAsync(engine);

        replayed.ShouldNotBeEmpty($"The fixtures of {engine} have no case.");
        foreach (var (name, lines) in replayed)
        {
            foreach (var line in lines)
            {
                MySqlFamilyEvents
                    .Decisions.Any(decision =>
                        line.StartsWith($"{Cli.LinePrefix}{engine}.{decision}:", StringComparison.Ordinal)
                    )
                    .ShouldBeTrue($"The case {name} printed {line}, which no decision names.");
            }
        }
    }

    // While Decisions is empty nothing is printed, and this holds.  A later unit adds a name, and then each name has
    // to be printed by a case of each engine whose flavour can write it, so that its event is recorded by a fixture.
    [Theory]
    [MemberData(nameof(MySqlFamilyScript.Engines), MemberType = typeof(MySqlFamilyScript))]
    public async Task Replay_EachDecision_IsPrintedByACaseOfEachEngineThatCanWriteIt(string engine)
    {
        var replayed = await ReplayAsync(engine);

        foreach (
            var decision in MySqlFamilyEvents.Decisions.Where(name => OnlyOn.GetValueOrDefault(name, engine) == engine)
        )
        {
            replayed
                .Any(found =>
                    found.Lines.Any(line =>
                        line.StartsWith($"{Cli.LinePrefix}{engine}.{decision}:", StringComparison.Ordinal)
                    )
                )
                .ShouldBeTrue($"No recorded case of {engine} prints {decision}.");
        }
    }

    // A describer that opens its session with the log of the replay, whatever log it is given.
    private sealed class Logging(IQueryDescriber inner, IRunLog replayLog) : IQueryDescriber
    {
        public SqlDialect Dialect => inner.Dialect;

        public IReadOnlyList<string> DecisionEvents => inner.DecisionEvents;

        public IReadOnlyList<string> SecretsOf(string connection, Func<string, string?> getEnvironmentVariable) =>
            inner.SecretsOf(connection, getEnvironmentVariable);

        public string? RewriteOf(string connection) => inner.RewriteOf(connection);

        public Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
            OpenRequest request,
            IRunLog log,
            CancellationToken cancellationToken
        ) => inner.OpenAsync(request, replayLog, cancellationToken);
    }
}
