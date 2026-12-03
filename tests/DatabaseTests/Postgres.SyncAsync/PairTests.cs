using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SqlSource.DatabaseTests.Postgres.SyncAsync.Scenarios;
using SqlSource.DatabaseTests.TestHarness.SyncAsync;
using Xunit;

namespace SqlSource.DatabaseTests.Postgres.SyncAsync;

// Each scenario's synchronous method beside its asynchronous twin.
[Collection(UsesPostgis.Name)]
public sealed class PairTests(PostgresDatabases databases)
{
    private static readonly IReadOnlyList<MethodPair> Pairs = MethodPairs.Find(typeof(PairTests).Assembly);

    public static TheoryData<string> Names => [.. AllScenarios.List.Select(static scenario => scenario.Name)];

    // Passes, is skipped or fails as PairVerdict.AssertAgreement says.
    [Theory]
    [MemberData(nameof(Names))]
    public async Task RunAsync_Scenario_SyncMatchesAsync(string name)
    {
        var scenario = AllScenarios.Named(name);
        var pair = Pairs.Single(pair => pair.Matches(scenario));
        await using var engine = new PostgresEngine(databases);
        var verdict = await PairRunner.RunAsync(engine, pair, scenario, KnownDifferences.All);
        verdict.AssertAgreement(name);
    }
}
