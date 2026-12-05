using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Repository;
using SqlSource.Snapshot;
using SqlSource.Testing.Snapshot;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;
using static SqlSource.Testing.Snapshot.TestSidecars;

namespace SqlSource.Tool.Tests.Describing;

// The guard that forces a decision on every change to a describer's fixtures.  The revision.json beside an engine's
// cases holds the revision of its describer and, for each case, the fingerprint of its expected.json and the reason
// that the case needs no new revision.  A fixture that changes fails here until the revision is raised, in
// DescriberRevisions and in revision.json, or a reason is recorded: docs/architecture/sidecar-format.md
// #describer-revision says how.  An engine of DarkEngines stays at revision 1, with or without fixtures, and is asked
// nothing else until its fixtures' folder exists; then it records a new fingerprint with no decision, since no user
// has an entry of it.
public sealed class DescriberRevisionGuardTests
{
    // The reason that every case of an engine of DarkEngines keeps, which the guard does not ask for.
    private const string RecordedWhileDark = "recorded while dark";

    // A type of the family whose name alone would not tell its facets apart.  Named by its class, since MySql alone is
    // the namespace of the family's describer tests.
    private static readonly MySqlType FamilyType = TestSidecars.MySql("varchar(36)", length: 36);

    public static TheoryData<string, string> Cases() => CasesOf(Engines);

    // The cases of the released engines, whose reasons are decisions.
    public static TheoryData<string, string> ReleasedCases() =>
        CasesOf(Engines.Where(static engine => !DarkEngines.HoldsDialect(engine)));

    private static TheoryData<string, string> CasesOf(IEnumerable<string> engines)
    {
        var data = new TheoryData<string, string>();
        foreach (var engine in engines)
        {
            foreach (var found in FixtureCases.Of(engine))
            {
                data.Add(engine, found.Name);
            }
        }

        return data;
    }

    // Each describable dialect's engine with the unreleased engines on, named as the tool names it in an entry
    // (EntryBuilder), so that a new engine is covered here, and fails here, until it has a revision and a
    // revision.json.  An engine of DarkEngines is not asked until its folder of fixtures exists.
    private static readonly string[] Engines =
    [
        .. AskedEngines(
            SqlDescribableDialects.All(new UnreleasedEngines(true)).Select(SqlDialectName.Canonical),
            static engine => Directory.Exists(Path.Combine(FixtureCases.Root, engine))
        ),
    ];

    public static TheoryData<string> EngineNames() => [with(Engines)];

    // Every engine of DarkEngines, with or without its fixtures.
    public static TheoryData<string> HeldEngineNames() =>
        [with(DarkEngines.All.Select(static engine => engine.Dialect))];

    [Theory]
    [MemberData(nameof(EngineNames))]
    public void Guard_Engine_HasARevisionAndARevisionJson(string engine)
    {
        _ = DescriberRevisions
            .Of(engine, Unreleased(engine))
            .ShouldNotBeNull(
                $"{engine} has no describer revision: add its constant and its arm of DescriberRevisions.Of, and "
                    + "its revision.json; see \"Adding a database engine\" in docs/architecture/generator.md"
            );
        File.Exists(Path.Combine(FixtureCases.Root, engine, "revision.json"))
            .ShouldBeTrue($"{engine} has no revision.json beside its describer fixtures");
    }

    // The constant the guard's message tells a change to raise is named as the engine's constant of
    // SidecarValues.Engine is, and is the engine's revision.
    [Theory]
    [MemberData(nameof(EngineNames))]
    public void Guard_ConstantOfTheEngine_IsItsRevision(string engine)
    {
        var name = ConstantOf(engine);

        var constant = typeof(DescriberRevisions)
            .GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .ShouldNotBeNull($"DescriberRevisions has no constant {name}, named as SidecarValues.Engine.{name} is");
        constant.IsLiteral.ShouldBeTrue();
        constant
            .GetRawConstantValue()
            .ShouldBeOfType<int>()
            .ShouldBe(DescriberRevisions.Of(engine, unreleased: true).ShouldNotBeNull());
    }

    [Theory]
    [MemberData(nameof(EngineNames))]
    public void Guard_Revision_IsTheEnginesRevision(string engine) =>
        DescriberRevisions.Of(engine, Unreleased(engine)).ShouldBe(Revision(engine).GetProperty("revision").GetInt32());

    // An engine of DarkEngines launches at revision 1: no user has an entry of it to go stale, so a change to its
    // fixtures raises nothing.
    [Theory]
    [MemberData(nameof(HeldEngineNames))]
    public void Guard_HeldEngine_IsAtRevisionOne(string engine) =>
        DescriberRevisions
            .Of(engine, unreleased: true)
            .ShouldBe(1, $"{engine} is not released: it stays at revision 1 until it launches");

    [Theory]
    [MemberData(nameof(EngineNames))]
    public void Guard_Cases_AreTheFixtureCases(string engine) =>
        Revision(engine)
            .GetProperty("cases")
            .EnumerateObject()
            .Select(static property => property.Name)
            .Order(StringComparer.Ordinal)
            .ShouldBe(FixtureCases.Of(engine).Select(static found => found.Name));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Guard_Case_HasTheFingerprintOfItsExpectedJson(string engine, string name)
    {
        var actual = FixtureFingerprint.Of(FixtureCases.Named(engine, name).Expected);

        var recorded = Case(engine, name).GetProperty("fingerprint").GetString();

        recorded.ShouldBe(actual, FingerprintMessage(engine, name, actual));
    }

    // A case of an engine of DarkEngines keeps the reason RecordedWhileDark, which is no decision, so it is not asked.
    [Theory]
    [MemberData(nameof(ReleasedCases))]
    public void Guard_Case_HasAReason(string engine, string name) =>
        Case(engine, name).GetProperty("reason").GetString().ShouldNotBeNullOrWhiteSpace();

    // Fails when AskedEngines asks an engine of DarkEngines that has no folder, leaves out one that has, leaves out a
    // released engine with or without one, or changes the order.  No dark engine has fixtures before its describer, so
    // the folders are made up.
    [Fact]
    public void AskedEngines_OfMadeUpFolders_LeavesOutTheHeldEnginesWithoutOne() =>
        AskedEngines(["postgres", "mysql", "mssql", "mariadb"], static engine => engine is "mariadb" or "postgres")
            .ShouldBe(["postgres", "mssql", "mariadb"]);

    [Fact]
    public void FingerprintMessage_OfAReleasedEngine_AsksForANewRevisionOrAReason() =>
        FingerprintMessage("postgres", "select-plain", "abc")
            .ShouldBe(
                "postgres/select-plain changed (fingerprint abc).  Raise DescriberRevisions.Postgres and the "
                    + "revision of revision.json, or record a new reason, written for this change and never the old "
                    + "one kept, that no user's entry changes; see "
                    + "docs/architecture/sidecar-format.md#describer-revision"
            );

    [Fact]
    public void FingerprintMessage_OfAHeldEngine_AsksForTheFingerprintAlone() =>
        FingerprintMessage("mysql", "select-plain", "abc")
            .ShouldBe(
                "mysql/select-plain changed (fingerprint abc).  mysql is not released: write the new fingerprint in "
                    + "revision.json, keep the reason 'recorded while dark' and raise nothing; see "
                    + "docs/architecture/sidecar-format.md#describer-revision"
            );

    [Fact]
    public void Fingerprint_ServerVersionAndProvenanceChanged_IsIgnored()
    {
        var expected = FixtureCases.Of(SidecarValues.Engine.Postgres)[0].Expected;
        var changed = expected
            .Replace("\"toolVersion\": \"fixture\"", "\"toolVersion\": \"other\"", StringComparison.Ordinal)
            .Replace("\"serverVersion\": \"18.6\"", "\"serverVersion\": \"19.0\"", StringComparison.Ordinal)
            .Replace("\"typeSource\": \"inferred\"", "\"typeSource\": \"declared\"", StringComparison.Ordinal);

        changed.ShouldNotBe(expected);
        FixtureFingerprint.Of(changed).ShouldBe(FixtureFingerprint.Of(expected));
    }

    [Fact]
    public void Fingerprint_AColumnsNullabilityChanged_Changes()
    {
        var expected = FixtureCases
            .Of(SidecarValues.Engine.Postgres)
            .Select(static found => found.Expected)
            .First(static text => text.Contains("\"nullable\": false", StringComparison.Ordinal));
        var changed = expected.Replace("\"nullable\": false", "\"nullable\": true", StringComparison.Ordinal);

        FixtureFingerprint.Of(changed).ShouldNotBe(FixtureFingerprint.Of(expected));
    }

    // A fixture of the family is read as its tool wrote it, so each facet of its type is in the fingerprint.
    [Theory]
    [MemberData(nameof(FamilyFacets))]
    public void Fingerprint_AFacetOfAFamilyTypeChanged_Changes(string engine, string facet)
    {
        var changed = facet switch
        {
            "dataType" => FamilyType with { DataType = "char" },
            "unsigned" => FamilyType with { Unsigned = true },
            "length" => FamilyType with { Length = 37 },
            "precision" => FamilyType with { Precision = 1 },
            "scale" => FamilyType with { Scale = 1 },
            "fractionalSeconds" => FamilyType with { FractionalSeconds = 1 },
            "labels" => FamilyType with { Labels = Of("a") },
            _ => throw new ArgumentOutOfRangeException(nameof(facet), facet, null),
        };
        var expected = SidecarWriter.Write(SidecarOf(Entry(engine: engine, columns: [Column(0, "id", FamilyType)])));
        var other = SidecarWriter.Write(SidecarOf(Entry(engine: engine, columns: [Column(0, "id", changed)])));

        FixtureFingerprint.Of(other).ShouldNotBe(FixtureFingerprint.Of(expected));
    }

    public static TheoryData<string, string> FamilyFacets()
    {
        var data = new TheoryData<string, string>();
        foreach (var engine in new[] { SidecarValues.Engine.MySql, SidecarValues.Engine.MariaDb })
        {
            foreach (
                var facet in new[]
                {
                    "dataType",
                    "unsigned",
                    "length",
                    "precision",
                    "scale",
                    "fractionalSeconds",
                    "labels",
                }
            )
            {
                data.Add(engine, facet);
            }
        }

        return data;
    }

    // The engines the guard asks about, in their order: a released engine always, and one of DarkEngines once it has a
    // folder of fixtures.
    private static List<string> AskedEngines(IEnumerable<string> engines, Func<string, bool> hasFolder) =>
        [.. engines.Where(engine => !DarkEngines.HoldsDialect(engine) || hasFolder(engine))];

    // The switch an engine's revision is asked under: on for an engine of DarkEngines, which has a revision only then.
    private static bool Unreleased(string engine) => DarkEngines.HoldsDialect(engine);

    // What the fingerprint's failure tells a change to do: decide for a released engine, and record alone for one of
    // DarkEngines.
    private static string FingerprintMessage(string engine, string name, string actual) =>
        DarkEngines.HoldsDialect(engine)
            ? $"{engine}/{name} changed (fingerprint {actual}).  {engine} is not released: write the new "
                + $"fingerprint in revision.json, keep the reason '{RecordedWhileDark}' and raise nothing; see "
                + "docs/architecture/sidecar-format.md#describer-revision"
            : $"{engine}/{name} changed (fingerprint {actual}).  Raise DescriberRevisions.{ConstantOf(engine)} and the "
                + "revision of revision.json, or record a new reason, written for this change and never the old one "
                + "kept, that no user's entry changes; see docs/architecture/sidecar-format.md#describer-revision";

    // The name of the constant of SidecarValues.Engine whose value is the engine.
    private static string ConstantOf(string engine) =>
        typeof(SidecarValues.Engine)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Single(field => field.IsLiteral && (string?)field.GetRawConstantValue() == engine)
            .Name;

    private static JsonElement Revision(string engine) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(FixtureCases.Root, engine, "revision.json"))).RootElement;

    private static JsonElement Case(string engine, string name) =>
        Revision(engine).GetProperty("cases").GetProperty(name);
}
