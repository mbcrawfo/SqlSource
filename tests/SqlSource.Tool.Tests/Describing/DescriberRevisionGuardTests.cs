using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.Tool.Tests.Describing;

// The guard that forces a decision on every change to a describer's fixtures.  The revision.json beside an engine's
// cases holds the revision of its describer and, for each case, the fingerprint of its expected.json and the reason
// that the case needs no new revision.  A fixture that changes fails here until the revision is raised, in
// DescriberRevisions and in revision.json, or a reason is recorded: docs/architecture/sidecar-format.md
// #describer-revision says how.
public sealed class DescriberRevisionGuardTests
{
    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var engine in Engines)
        {
            foreach (var found in FixtureCases.Of(engine))
            {
                data.Add(engine, found.Name);
            }
        }

        return data;
    }

    // Each describable dialect's engine, named as the tool names it in an entry (EntryBuilder), so that a new engine
    // is covered here, and fails here, until it has a revision and a revision.json.
    private static readonly string[] Engines =
    [
        .. SqlDescribableDialects.All(UnreleasedEngines.Off).Select(SqlDialectName.Canonical),
    ];

    public static TheoryData<string> EngineNames()
    {
        var data = new TheoryData<string>();
        foreach (var engine in Engines)
        {
            data.Add(engine);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EngineNames))]
    public void Guard_Engine_HasARevisionAndARevisionJson(string engine)
    {
        _ = DescriberRevisions
            .Of(engine, unreleased: false)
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
        DescriberRevisions.Of(engine, unreleased: false).ShouldBe(Revision(engine).GetProperty("revision").GetInt32());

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

        recorded.ShouldBe(
            actual,
            $"{engine}/{name} changed (fingerprint {actual}).  Raise DescriberRevisions.{ConstantOf(engine)} and the "
                + "revision of revision.json, or record a new reason, written for this change and never the old one "
                + "kept, that no user's entry changes; see docs/architecture/sidecar-format.md#describer-revision"
        );
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Guard_Case_HasAReason(string engine, string name) =>
        Case(engine, name).GetProperty("reason").GetString().ShouldNotBeNullOrWhiteSpace();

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
