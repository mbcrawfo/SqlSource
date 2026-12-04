using System;
using System.IO;
using Shouldly;
using SqlSource.Tool.Bundles;
using SqlSource.Tool.Logging;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Bundles;

// The lines replay prints of a describer's events: the decisions it names, of its own engine, and every event under
// --verbose.
public sealed class ReplayLinesTests : IDisposable
{
    private readonly RecordingLog _inner = new();
    private readonly StringWriter _output = new() { NewLine = "\n" };

    public void Dispose() => _output.Dispose();

    private ReplayLines Lines(bool verbose = false, string engine = "postgres", params string[] decisions) =>
        new(
            _inner,
            _output,
            verbose,
            engine,
            decisions.Length == 0 ? ["walk.node", "walk.column", "table-match"] : decisions
        );

    [Fact]
    public void Write_WalkNode_WritesALine()
    {
        Lines()
            .Write(
                "postgres.walk.node",
                new("node", "Hash Join"),
                new("depth", 2L),
                new("nullable", true),
                new("sides", LogValue.ListOfTexts(["left", "say \"hi\"\nthere"])),
                new("none", LogValue.Null),
                new("at", LogValue.MapOf(new LogMember("table", "users")))
            );

        _output
            .ToString()
            .ShouldBe(
                "sqlsource: postgres.walk.node: node=\"Hash Join\" depth=2 nullable=true "
                    + "sides=[\"left\",\"say \\\"hi\\\"\\nthere\"] none=null at={\"table\":\"users\"}\n"
            );
    }

    [Theory]
    [InlineData("postgres", "postgres.walk.column", "walk.column")]
    [InlineData("postgres", "postgres.table-match", "table-match")]
    [InlineData("mssql", "mssql.table-match", "table-match")]
    [InlineData("mysql", "mysql.join.side", "join.side")]
    public void Write_ListedDecisionOfTheEngine_WritesALine(string engine, string name, string decision)
    {
        Lines(engine: engine, decisions: decision).Write(name, new LogMember("query", "GetUser"));

        _output.ToString().ShouldBe($"sqlsource: {name}: query=\"GetUser\"\n");
    }

    // A decision of another engine, a name that is not listed, and a listed name without its engine are no decisions
    // of this one.
    [Theory]
    [InlineData("mssql.table-match")]
    [InlineData("postgres.walk")]
    [InlineData("table-match")]
    [InlineData("postgrestable-match")]
    public void Write_NameThatIsNotAListedDecisionOfTheEngine_WritesNoLine(string name)
    {
        Lines(engine: "postgres", decisions: "table-match").Write(name, new LogMember("query", "GetUser"));

        _output.ToString().ShouldBeEmpty();
    }

    [Fact]
    public void Write_NoDecisions_WritesNoLineUnlessVerbose()
    {
        var none = new ReplayLines(_inner, _output, verbose: false, "postgres", []);
        none.Write("postgres.table-match", new LogMember("query", "GetUser"));
        _output.ToString().ShouldBeEmpty();

        new ReplayLines(_inner, _output, verbose: true, "postgres", []).Write(
            "mssql.table-match",
            new LogMember("query", "GetUser")
        );
        _output.ToString().ShouldBe("sqlsource: mssql.table-match: query=\"GetUser\"\n");
    }

    [Fact]
    public void Write_OtherEvent_WritesNoLineUnlessVerbose()
    {
        Lines().Write("postgres.prepare", new LogMember("query", "GetUser"));
        Lines().Write("postgres.walk", new LogMember("query", "GetUser"));
        _output.ToString().ShouldBeEmpty();

        Lines(verbose: true).Write("postgres.prepare", new LogMember("query", "GetUser"));
        _output.ToString().ShouldBe("sqlsource: postgres.prepare: query=\"GetUser\"\n");
    }

    [Fact]
    public void Write_AnyEvent_PassesToTheInnerLog()
    {
        var lines = Lines();

        lines.Write("postgres.prepare", new LogMember("query", "GetUser"));
        lines.Write("postgres.walk.node", new LogMember("node", "Seq Scan"));

        _inner.Events.Count.ShouldBe(2);
        _inner.Events[0].Name.ShouldBe("postgres.prepare");
        RecordingLog.Member(_inner.Events[1].Members, "node").ShouldBe((LogValue)"Seq Scan");
        lines.Writes.ShouldBeTrue();
    }
}
