using Shouldly;
using SqlSource.DatabaseTests.SqlServer.SyncAsync.Scenarios;
using SqlSource.DatabaseTests.TestHarness.SyncAsync;
using Xunit;

namespace SqlSource.DatabaseTests.SqlServer.SyncAsync;

// The check that every generated pair has its scenarios, which reads only the assembly and the lists, so no test needs
// the server.
public sealed class ScenarioCoverageTests
{
    [Fact]
    public void Find_GeneratedPairs_EachHasItsScenarios() =>
        string.Join(
                "\n",
                ScenarioCoverage.GapsOf(MethodPairs.Find(typeof(ScenarioCoverageTests).Assembly), AllScenarios.List)
            )
            .ShouldBeEmpty();
}
