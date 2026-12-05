using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Testing.Snapshot;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.Describers;

// The seam a describer is written against: the registry, the exchange, and the describer of the tests itself.
public sealed class DescriberTests
{
    [Fact]
    public void Find_DialectWithADescriber_GivesIt()
    {
        var postgres = new FakeDescriber();
        var mssql = new FakeDescriber(SqlDialect.SqlServer);

        var registry = new DescriberRegistry([postgres, mssql]);

        registry.Find(SqlDialect.PostgreSql).ShouldBeSameAs(postgres);
        registry.Find(SqlDialect.SqlServer).ShouldBeSameAs(mssql);
    }

    [Fact]
    public void All_Describers_AreInTheOrderGiven()
    {
        var mssql = new FakeDescriber(SqlDialect.SqlServer);
        var postgres = new FakeDescriber();

        new DescriberRegistry([mssql, postgres]).All.ShouldBe([mssql, postgres]);
    }

    // The released tool describes every dialect the generator can count as describable, one describer each, so no
    // query of the released tool is SQLSRC216.  The held engines' are among them whatever the switch: the host is made
    // before a project, which holds the switch, is read.
    [Fact]
    public void CreateDescribers_EveryDescribableDialect_HasOneDescriber()
    {
        var registry = ToolHost.CreateDescribers();

        registry
            .All.Select(static describer => describer.Dialect)
            .ShouldBe(SqlDescribableDialects.All(new UnreleasedEngines(true)), ignoreOrder: true);
        foreach (var dialect in SqlDescribableDialects.All(new UnreleasedEngines(true)))
        {
            registry.Find(dialect).ShouldNotBeNull().Dialect.ShouldBe(dialect);
        }
    }

    [Fact]
    public void Find_DialectWithoutADescriber_GivesNull() =>
        new DescriberRegistry([new FakeDescriber()]).Find(SqlDialect.SqlServer).ShouldBeNull();

    // The registry's own refusal, which names the dialect: the dictionary it builds would refuse a second key too.
    [Fact]
    public void Constructor_TwoDescribersOfOneDialect_Throws()
    {
        var thrown = Should.Throw<ArgumentException>(() =>
            new DescriberRegistry([new FakeDescriber(), new FakeDescriber()])
        );

        thrown.ParamName.ShouldBe("describers");
        thrown.Message.ShouldBe("Two describers are given for the dialect PostgreSql. (Parameter 'describers')");
    }

    // The registry of the tests' hosts, which has no describer: the released tool's is ToolHost.CreateDescribers.
    [Fact]
    public void Empty_EveryDescribableDialect_HasNoDescriber()
    {
        foreach (var dialect in SqlDescribableDialects.All(UnreleasedEngines.Off))
        {
            DescriberRegistry.Empty.Find(dialect).ShouldBeNull();
        }
    }

    [Fact]
    public async Task AskAsync_LiveExchange_CallsLiveWithTheRequest()
    {
        var answer = await LiveExchange.Instance.AskAsync(
            "double",
            21,
            static (request, _) => Task.FromResult(request * 2),
            TestContext.Current.CancellationToken
        );

        answer.ShouldBe(42);
    }

    [Fact]
    public async Task OpenAsync_DescriberOfTheTests_MakesEveryCallThroughTheExchange()
    {
        var describer = new FakeDescriber();
        var capture = new DescribeCapture(SidecarValues.Engine.Postgres);
        var exchange = new CapturingExchange(LiveExchange.Instance, capture);
        var token = TestContext.Current.CancellationToken;

        var opened = await describer.OpenAsync("billing", "Host=db", exchange);
        await using var session = opened.Value.ShouldNotBeNull();
        var described = await session.DescribeAsync(CaptureInputs.GetUser, token);

        capture.Calls.Select(call => call.Method).ShouldBe(["open", "describe"]);
        described.Value.ShouldBe(FakeDescriber.NoRows);
        describer.Opened.ShouldHaveSingleItem().Database.ShouldBe("billing");
        describer.Described.ShouldHaveSingleItem().Name.ShouldBe("GetUser");
    }

    private static async Task<IDescribeSession> OpenAsync(FakeDescriber describer)
    {
        var opened = await describer.OpenAsync("billing", "Host=db");
        return opened.Value.ShouldNotBeNull();
    }

    // What the describer of the tests is given goes through its plain records and comes back as it was.
    [Fact]
    public async Task DescribeAsync_DescriptionWithEveryPart_ComesBackEqual()
    {
        var describer = new FakeDescriber { Server = FakeDescriber.ServerWith("17.1", "4.5.6") };
        describer.Descriptions["GetUser"] = FakeDescriber.TypedRows;

        await using var session = await OpenAsync(describer);
        var described = await session.DescribeAsync(CaptureInputs.GetUser, TestContext.Current.CancellationToken);

        described.Value.ShouldBe(FakeDescriber.TypedRows);
        session.Server.ShouldBe(describer.Server);
    }

    [Fact]
    public async Task DescribeAsync_FailureGivenToTheDescriber_ComesBackWithEveryPart()
    {
        var describer = new FakeDescriber();
        describer.Failures["GetUser"] = FakeDescriber.Failure(
            "GetUser",
            DescribeStep.Explain,
            "check the SQL",
            "line one",
            "line two"
        );

        await using var session = await OpenAsync(describer);
        var described = await session.DescribeAsync(CaptureInputs.GetUser, TestContext.Current.CancellationToken);

        described.Value.ShouldBeNull();
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC999");
        failure
            .Descriptor.MessageFormat.ToString(CultureInfo.InvariantCulture)
            .ShouldBe("The server rejected the query '{0}'");
        failure.Descriptor.HelpLinkUri.ShouldBe("https://example.test/sqlsrc999");
        failure.Arguments.ToArray().ShouldBe(["GetUser"]);
        failure.Step.ShouldBe(DescribeStep.Explain);
        failure.ServerLines.ToArray().ShouldBe(["line one", "line two"]);
        failure.Help.ShouldBe("check the SQL");
    }

    // The sidecar reads a SQL Server type, but the records the describer of the tests puts through the exchange
    // (FakeCalls) carry only PostgreSQL's types and those of an engine the sidecar's model does not know: a SQL Server
    // type is refused there, since SQL Server's describer carries its own records.
    [Fact]
    public async Task DescribeAsync_DescriptionWithASqlServerType_IsNotCarriedThroughTheExchange()
    {
        var describer = new FakeDescriber();
        describer.Descriptions["GetUser"] = FakeDescriber.NoRows with
        {
            Parameters = TestSidecars.Of(new DescribedParameter("id", TestSidecars.SqlServer(), null)),
        };

        await using var session = await OpenAsync(describer);

        _ = await Should.ThrowAsync<NotSupportedException>(async () =>
            await session.DescribeAsync(CaptureInputs.GetUser, TestContext.Current.CancellationToken)
        );
    }

    // A record prints its members, and one of these is a secret.
    [Fact]
    public void ToString_OpenRequest_LeavesTheConnectionOut()
    {
        var request = new OpenRequest("billing", Secrets.ConnectionWithWord, LiveExchange.Instance, new TestClock());

        request.ToString().ShouldBe("OpenRequest { Database = billing }");
    }

    [Theory]
    [InlineData(nameof(DescribeStep.DescribeParameters), "describe parameters")]
    [InlineData(nameof(DescribeStep.CheckParameters), "check parameters")]
    [InlineData(nameof(DescribeStep.DescribeColumns), "describe columns")]
    [InlineData(nameof(DescribeStep.Catalog), "catalog")]
    [InlineData(nameof(DescribeStep.Explain), "explain")]
    [InlineData(nameof(DescribeStep.Walk), "walk")]
    [InlineData(nameof(DescribeStep.TableMatch), "table match")]
    [InlineData(nameof(DescribeStep.ResolveType), "resolve type")]
    [InlineData(nameof(DescribeStep.WriteSidecar), "write sidecar")]
    public void Of_Step_IsItsNameInTheLog(string step, string name) =>
        DescribeStepName.Of(Enum.Parse<DescribeStep>(step)).ShouldBe(name);
}
