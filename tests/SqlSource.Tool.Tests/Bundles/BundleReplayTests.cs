using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Testing.Snapshot;
using SqlSource.Tool.Bundles;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Testing;
using SqlSource.Tool.Testing.Bundles;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Bundles;

// A bundle replayed through its engine's describer with no database: what it gives, what it refuses, and the question
// its capture does not answer.
public sealed class BundleReplayTests
{
    // Each case of the describers' fixtures as its engine and its name.  DescriberFixtureTests lists them, so a build
    // that copied none fails there.
    public static TheoryData<string, string> Cases =>
        [
            with(
                FixtureCases
                    .Of("postgres")
                    .Concat(FixtureCases.Of("mssql"))
                    .Select(static found => (found.Engine, found.Name))
            ),
        ];

    // The bundle of a case with one call removed from its capture.
    private static Bundle Without(string engine, string name, string method)
    {
        var bundle = BundleReplays.OfCase(engine, name);
        var cut = new DescribeCapture(engine);
        foreach (var call in BundleReplays.CaptureOf(bundle).Calls.Where(call => call.Method != method))
        {
            cut.Add(call);
        }

        return BundleReplays.WithCapture(bundle, cut);
    }

    // A bundle of MySQL: a case of PostgreSQL's fixtures, whose query.sql MySQL reads, with a capture of MySQL.
    private static Bundle MySqlBundle() =>
        BundleReplays.WithCapture(BundleReplays.OfCase("postgres", "select-plain"), new DescribeCapture("mysql"));

    // The released tool's describers and one of MySQL, which no version of the tool registers yet.
    private static DescriberRegistry WithMySql(UnaskedDescriber mysql) =>
        new([.. ToolHost.CreateDescribers().All, mysql]);

    // The bundle with its expected.json of another sidecar format.
    private static Bundle WithFormatVersion(Bundle bundle, int version)
    {
        var sidecar = JsonNode.Parse(bundle.Expected.ShouldNotBeNull()).ShouldNotBeNull();
        sidecar["formatVersion"] = version;
        return bundle with { Expected = sidecar.ToJsonString() };
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task RunAsync_EveryFixture_GivesItsExpectedEntry(string engine, string name)
    {
        var bundle = BundleReplays.OfCase(engine, name);
        var expected = BundleReplay.ExpectedOf(bundle, BundleInfos.Path);

        var replayed = await BundleReplays.ReplayAsync(bundle, BundleInfos.Path);

        expected.Failure.ShouldBeNull();
        var entry = expected.Value.ShouldBeOfType<ReplayOutcome.Described>().Entry;
        // The entry a replay gives is this tool's.
        replayed
            .ShouldBeOfType<ReplayOutcome.Described>()
            .Entry.ShouldBe(entry with { ToolVersion = PackageVersion.Prefix });
    }

    [Fact]
    public async Task RunAsync_CaptureWithoutItsExplain_IsMissedNamingExplain()
    {
        var replayed = await BundleReplays.ReplayAsync(
            Without("postgres", "select-left-join", "explain"),
            BundleInfos.Path
        );

        var missed = replayed.ShouldBeOfType<ReplayOutcome.Missed>();
        missed.Method.ShouldBe("explain");
        missed.Reason.ShouldStartWith("The capture has no further answer to 'explain' for the request ");
    }

    [Fact]
    public async Task RunAsync_CaptureWithoutItsDeallocate_IsMissedWhileDescribing()
    {
        var replayed = await BundleReplays.ReplayAsync(
            Without("postgres", "update-inferred", "deallocate"),
            BundleInfos.Path
        );

        replayed.ShouldBeOfType<ReplayOutcome.Missed>().Method.ShouldBe("deallocate");
    }

    // The answer of open lacks the value of a setting, a member that is not nullable.
    [Fact]
    public async Task RunAsync_AnswerMissingAMemberThatIsNotNullable_IsMissed()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain");
        var capture = BundleReplays.CaptureOf(bundle);
        var cut = new DescribeCapture(capture.Engine);
        foreach (var call in capture.Calls)
        {
            if (call.Method != "open")
            {
                cut.Add(call);
                continue;
            }

            var answer = JsonNode.Parse(call.Answer.GetRawText()).ShouldNotBeNull();
            answer["settings"].ShouldNotBeNull()[0].ShouldNotBeNull().AsObject().Remove("value").ShouldBeTrue();
            using var document = JsonDocument.Parse(answer.ToJsonString());
            cut.Add(new CaptureCall(call.Method, call.Request, document.RootElement.Clone()));
        }

        var replayed = await BundleReplays.ReplayAsync(BundleReplays.WithCapture(bundle, cut), BundleInfos.Path);

        var missed = replayed.ShouldBeOfType<ReplayOutcome.Missed>();
        missed.Method.ShouldBe("open");
        missed.Reason.ShouldBe(
            "The capture's answer to 'open' cannot be read as PostgresOpenAnswer: its member "
                + "'settings[0].value' is null or missing"
        );
    }

    // A miss made without a method is one still, and never an exception of the run.
    [Fact]
    public async Task RunAsync_MissWithoutAMethod_IsMissedAsAnUnknownQuestion()
    {
        var replayed = await BundleReplays.ReplayAsync(
            BundleReplays.OfCase("postgres", "select-plain"),
            BundleInfos.Path,
            new DescriberRegistry([new ThrowingDescriber(static _ => new CaptureMissException("No answer."))])
        );

        replayed.ShouldBe(new ReplayOutcome.Missed("an unknown question", "No answer."));
    }

    [Fact]
    public async Task RunAsync_PrepareAnsweredWith42P18_IsRefusedWithIdAndStep()
    {
        var replayed = await BundleReplays.ReplayAsync(BundleReplays.PrepareTypeNotDetermined(), BundleInfos.Path);

        replayed.ShouldBe(new ReplayOutcome.Refused("SQLSRC226", "describe parameters"));
    }

    [Fact]
    public async Task RunAsync_Events_HaveTheEngineBeforeTheirNames()
    {
        var log = new RecordingLog();

        _ = await BundleReplays.ReplayAsync(
            BundleReplays.OfCase("postgres", "select-left-join"),
            BundleInfos.Path,
            log: log
        );

        log.Events.Select(static written => written.Name).ShouldContain("postgres.walk.node");
        log.Events.ShouldAllBe(static written => written.Name.StartsWith("postgres.", StringComparison.Ordinal));
    }

    [Fact]
    public void Plan_DialectMarkerOfAnotherDialect_IsSqlsrc288()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with
        {
            Query = "-- dialect: mssql\n-- name: GetOne\nSELECT 1;\n",
        };

        var planned = BundleReplay.Plan(bundle, "postgres", BundleInfos.Path, TestContext.Current.CancellationToken);

        var error = planned.Failure.ShouldNotBeNull();
        error.Descriptor.Id.ShouldBe("SQLSRC288");
        error.Path.ShouldBe(BundleInfos.Path);
        error
            .Arguments.ToArray()
            .ShouldBe(["query.sql is read as 'mssql', and the bundle is of the engine 'postgres'"]);
    }

    [Fact]
    public void Plan_TwoQueries_IsSqlsrc288()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with
        {
            Query = "-- name: One\nSELECT 1;\n\n-- name: Two\nSELECT 2;\n",
        };

        var planned = BundleReplay.Plan(bundle, "postgres", BundleInfos.Path, TestContext.Current.CancellationToken);

        planned
            .Failure.ShouldNotBeNull()
            .Arguments.ToArray()
            .ShouldBe(["query.sql holds 2 queries, and a bundle holds one"]);
    }

    [Fact]
    public void Plan_QueryThatCannotBeParsed_IsSqlsrc288()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with
        {
            Query = "-- name: GetOne\nSELECT 'unterminated;\n",
        };

        var planned = BundleReplay.Plan(bundle, "postgres", BundleInfos.Path, TestContext.Current.CancellationToken);

        var error = planned.Failure.ShouldNotBeNull();
        error.Descriptor.Id.ShouldBe("SQLSRC288");
        error.Arguments[0].ShouldStartWith("query.sql cannot be parsed: SQLSRC");
    }

    [Fact]
    public void Plan_EngineThatIsNoDialect_IsSqlsrc291()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain");

        var planned = BundleReplay.Plan(bundle, "db2", BundleInfos.Path, TestContext.Current.CancellationToken);

        var error = planned.Failure.ShouldNotBeNull();
        error.Descriptor.Id.ShouldBe("SQLSRC291");
        error.Arguments.ToArray().ShouldBe(["db2"]);
    }

    // A pin for the unit that releases MySQL: its dialect is read, and no bundle of it is replayed while it is
    // unreleased.
    [Fact]
    public void Prepare_BundleOfEngineMysql_IsSqlsrc291WhileMysqlIsUnreleased()
    {
        var prepared = BundleReplay.Prepare(
            MySqlBundle(),
            BundleInfos.Path,
            ToolHost.Create().Describers,
            UnreleasedEngines.Off,
            TestContext.Current.CancellationToken
        );

        var error = prepared.Failure.ShouldNotBeNull();
        error.Descriptor.Id.ShouldBe("SQLSRC291");
        error.Arguments.ToArray().ShouldBe(["mysql"]);
    }

    // The gate, and not the registry, refuses it: a host that has a describer of MySQL still gives the bundle no
    // describer while the switch is off.
    [Fact]
    public void Prepare_BundleOfAHeldEngineWithTheSwitchOff_IsSqlsrc291()
    {
        var prepared = BundleReplay.Prepare(
            MySqlBundle(),
            BundleInfos.Path,
            WithMySql(new UnaskedDescriber(SqlDialect.MySql)),
            UnreleasedEngines.Off,
            TestContext.Current.CancellationToken
        );

        var error = prepared.Failure.ShouldNotBeNull();
        error.Descriptor.Id.ShouldBe("SQLSRC291");
        error.Arguments.ToArray().ShouldBe(["mysql"]);
    }

    // The gate stands before the plan: a held engine's query.sql is not read while the switch is off, so a file that
    // could not be planned is the engine's SQLSRC291 and not SQLSRC288.
    [Fact]
    public void Prepare_BundleOfAHeldEngineThatCannotBePlannedWithTheSwitchOff_IsSqlsrc291()
    {
        var bundle = MySqlBundle() with { Query = "-- name: A\nSELECT 1;\n-- name: B\nSELECT 2;\n" };

        var prepared = BundleReplay.Prepare(
            bundle,
            BundleInfos.Path,
            WithMySql(new UnaskedDescriber(SqlDialect.MySql)),
            UnreleasedEngines.Off,
            TestContext.Current.CancellationToken
        );

        prepared.Failure.ShouldNotBeNull().Descriptor.Id.ShouldBe("SQLSRC291");
    }

    [Fact]
    public void Prepare_BundleOfAHeldEngineWithTheSwitchOn_ReachesItsDescriber()
    {
        var mysql = new UnaskedDescriber(SqlDialect.MySql);

        var prepared = BundleReplay.Prepare(
            MySqlBundle(),
            BundleInfos.Path,
            WithMySql(mysql),
            new UnreleasedEngines(true),
            TestContext.Current.CancellationToken
        );

        prepared.Failure.ShouldBeNull();
        prepared.Value.ShouldNotBeNull().Describer.ShouldBeSameAs(mysql);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Prepare_BundleOfAReleasedEngine_IsPreparedWhateverTheSwitch(bool on)
    {
        var prepared = BundleReplay.Prepare(
            BundleReplays.OfCase("postgres", "select-plain"),
            BundleInfos.Path,
            ToolHost.Create().Describers,
            new UnreleasedEngines(on),
            TestContext.Current.CancellationToken
        );

        prepared.Failure.ShouldBeNull();
        prepared.Value.ShouldNotBeNull().Describer.Dialect.ShouldBe(SqlDialect.PostgreSql);
    }

    [Fact]
    public void Plan_Case_IsAsTheFixturesPlanIt()
    {
        var fixture = FixtureCases.Named("postgres", "select-left-join");
        var token = TestContext.Current.CancellationToken;

        var planned = BundleReplay.Plan(WrittenBundles.Read(fixture.Folder), "postgres", BundleInfos.Path, token);

        var (query, dialectChoice) = FixtureReplay.Plan(fixture, token);
        planned.Value.DialectChoice.ShouldBe(dialectChoice);
        planned.Value.Query.Hash.ShouldBe(query.Hash);
        planned.Value.Query.Database.ShouldBe(query.Database);
    }

    [Fact]
    public void EngineOf_BundleJson_IsItsEngine()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with { Info = BundleInfos.Sample("mssql") };

        BundleReplay.EngineOf(bundle).ShouldBe("mssql");
    }

    [Fact]
    public void EngineOf_FolderWithoutBundleJson_IsTheCapturesEngine() =>
        BundleReplay.EngineOf(BundleReplays.OfCase("mssql", "select-left-join")).ShouldBe("mssql");

    [Fact]
    public void CaptureOf_CaptureVersionTwo_IsSqlsrc289()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain");
        bundle = bundle with
        {
            Capture = bundle.Capture.Replace(
                "\"captureVersion\": 1",
                "\"captureVersion\": 2",
                StringComparison.Ordinal
            ),
        };

        var error = BundleReplay.CaptureOf(bundle, BundleInfos.Path).Failure.ShouldNotBeNull();

        error.Descriptor.Id.ShouldBe("SQLSRC289");
        error.Arguments.ToArray().ShouldBe(["captureVersion", "2", "1"]);
    }

    [Fact]
    public void CaptureOf_CaptureThatIsNotJson_IsSqlsrc288()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with { Capture = "{ calls" };

        var error = BundleReplay.CaptureOf(bundle, BundleInfos.Path).Failure.ShouldNotBeNull();

        error.Descriptor.Id.ShouldBe("SQLSRC288");
        error.Arguments[0].ShouldStartWith("the capture is not JSON: ");
    }

    [Fact]
    public void CaptureOf_EngineOtherThanBundleJsons_IsSqlsrc288()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with { Info = BundleInfos.Sample("mssql") };

        var error = BundleReplay.CaptureOf(bundle, BundleInfos.Path).Failure.ShouldNotBeNull();

        error.Descriptor.Id.ShouldBe("SQLSRC288");
        error.Arguments.ToArray().ShouldBe(["bundle.json names the engine 'mssql', and capture.json 'postgres'"]);
    }

    [Fact]
    public void ExpectedOf_NoExpectedAndAFailure_IsTheFailure()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with
        {
            Info = BundleInfos.Sample("postgres", outcome: BundleOutcome.Failure("SQLSRC226", "describe parameters")),
            Expected = null,
        };

        BundleReplay
            .ExpectedOf(bundle, BundleInfos.Path)
            .Value.ShouldBe(new ReplayOutcome.Refused("SQLSRC226", "describe parameters"));
    }

    [Fact]
    public void ExpectedOf_NoExpectedAndNoBundleJson_IsNull()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with { Expected = null };

        var expected = BundleReplay.ExpectedOf(bundle, BundleInfos.Path);

        expected.Succeeded.ShouldBeTrue();
        expected.Value.ShouldBeNull();
    }

    [Fact]
    public void ExpectedOf_ExpectedAndAFailureInBundleJson_IsTheEntry()
    {
        var recorded = BundleReplays.OfCase("postgres", "select-plain");
        var bundle = recorded with
        {
            Info = BundleInfos.Sample("postgres", outcome: BundleOutcome.Failure("SQLSRC226", "describe parameters")),
        };

        var expected = BundleReplay.ExpectedOf(bundle, BundleInfos.Path);

        expected.Failure.ShouldBeNull();
        expected
            .Value.ShouldBeOfType<ReplayOutcome.Described>()
            .Entry.ShouldBe(
                BundleReplay
                    .ExpectedOf(recorded, BundleInfos.Path)
                    .Value.ShouldBeOfType<ReplayOutcome.Described>()
                    .Entry
            );
    }

    // A bundle of the family's dialect is read by its gate, so its expected.json keeps the family's types: read off,
    // each would be its name alone, and differ from the type that the replay gives.
    [Fact]
    public void ExpectedOf_BundleOfMySqlWithAFamilyType_IsTheEntryWithItsMySqlType()
    {
        var type = TestSidecars.MySql("int unsigned", unsigned: true);
        var bundle = MySqlBundle() with
        {
            Expected = SidecarWriter.Write(
                TestSidecars.SidecarOf(
                    TestSidecars.Entry(
                        engine: SidecarValues.Engine.MySql,
                        columns: [TestSidecars.Column(0, "id", type)]
                    )
                )
            ),
        };

        var expected = BundleReplay.ExpectedOf(bundle, BundleInfos.Path);

        expected.Failure.ShouldBeNull();
        expected.Value.ShouldBeOfType<ReplayOutcome.Described>().Entry.Columns.ShouldNotBeNull()[0].Type.ShouldBe(type);
    }

    [Fact]
    public void ExpectedOf_EntryInBundleJsonAndNoExpected_IsNull()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with
        {
            Info = BundleInfos.Sample("postgres", outcome: BundleOutcome.Entry),
            Expected = null,
        };

        var expected = BundleReplay.ExpectedOf(bundle, BundleInfos.Path);

        expected.Failure.ShouldBeNull();
        expected.Value.ShouldBeNull();
    }

    [Fact]
    public void ExpectedOf_SidecarOfTwoEntries_IsSqlsrc288()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain");
        var sidecar = JsonNode.Parse(bundle.Expected.ShouldNotBeNull()).ShouldNotBeNull();
        var queries = sidecar["queries"].ShouldNotBeNull().AsObject();
        queries["Other"] = queries["GetEverything"].ShouldNotBeNull().DeepClone();

        var error = BundleReplay
            .ExpectedOf(bundle with { Expected = sidecar.ToJsonString() }, BundleInfos.Path)
            .Failure;

        error.ShouldNotBeNull().Descriptor.Id.ShouldBe("SQLSRC288");
        error.Arguments.ToArray().ShouldBe(["expected.json holds 2 entries, and a bundle's holds one"]);
    }

    // The expected answer of a newer sidecar format is a bundle of a newer tool, since a folder may have no
    // bundle.json to say so.
    [Fact]
    public void ExpectedOf_SidecarOfANewerFormat_IsSqlsrc289()
    {
        var bundle = WithFormatVersion(BundleReplays.OfCase("postgres", "select-plain"), SidecarFormat.Version + 1);

        var error = BundleReplay.ExpectedOf(bundle, BundleInfos.Path).Failure.ShouldNotBeNull();

        error.Descriptor.Id.ShouldBe("SQLSRC289");
        error.Path.ShouldBe(BundleInfos.Path);
        error
            .Arguments.ToArray()
            .ShouldBe([
                "formatVersion",
                (SidecarFormat.Version + 1).ToString(CultureInfo.InvariantCulture),
                SidecarFormat.Version.ToString(CultureInfo.InvariantCulture),
            ]);
    }

    // One of an older format is no sidecar this tool reads, and no newer tool reads it either.
    [Fact]
    public void ExpectedOf_SidecarOfAnOlderFormat_IsSqlsrc288()
    {
        var bundle = WithFormatVersion(BundleReplays.OfCase("postgres", "select-plain"), SidecarFormat.Version - 1);

        var error = BundleReplay.ExpectedOf(bundle, BundleInfos.Path).Failure.ShouldNotBeNull();

        error.Descriptor.Id.ShouldBe("SQLSRC288");
        error
            .Arguments.ToArray()
            .ShouldBe([
                $"expected.json is of the sidecar format {SidecarFormat.Version - 1}, and this version of sqlsource "
                    + $"reads {SidecarFormat.Version}",
            ]);
    }

    [Fact]
    public void ExpectedOf_SidecarThatIsMalformed_IsSqlsrc288()
    {
        var bundle = BundleReplays.OfCase("postgres", "select-plain") with { Expected = "[]" };

        var error = BundleReplay.ExpectedOf(bundle, BundleInfos.Path).Failure.ShouldNotBeNull();

        error.Descriptor.Id.ShouldBe("SQLSRC288");
        error.Arguments.ToArray().ShouldBe(["expected.json is not a sidecar: it is not one JSON object"]);
    }
}
