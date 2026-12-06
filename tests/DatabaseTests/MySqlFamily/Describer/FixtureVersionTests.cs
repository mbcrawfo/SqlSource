using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Shouldly;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// The fixture cases of the engine's describer were recorded against the default image: the capture.json and the
// expected.json of each carry the version its session read, which the registry records as SessionVersionOf cuts it.
// FixtureCasesTests compares a live entry with its expected.json whatever the version, because CI describes the cases
// on the oldest supported server too; this is what fails when the default image moves and the cases are not recorded
// again.  It needs no server.
public sealed partial class FixtureVersionTests
{
    private static readonly IReadOnlyList<FixtureCase> Found = FixtureCases.InFolder(FamilyDatabases.Fixtures.Folder);

    public static TheoryData<string> Cases => [with(Found.Select(static found => found.Name))];

    [Theory]
    [MemberData(nameof(Cases))]
    public void Recorded_Case_IsOfTheVersionOfTheDefaultImage(string name)
    {
        var fixture = Found.Single(found => found.Name == name);
        var version = FamilyDatabases.SessionVersionOf(
            FamilyDatabases.Images.VersionOf(FamilyDatabases.Images.Default).ShouldNotBeNull()
        );

        VersionsIn(OpenVersion().Matches(fixture.Capture)).ShouldBe([version], "the capture.json");
        VersionsIn(ServerVersion().Matches(fixture.Expected)).ShouldBe([version], "the expected.json");
    }

    private static string[] VersionsIn(MatchCollection matches) =>
        [.. matches.Select(static match => match.Groups[1].Value).Distinct()];

    // As CaptureJson writes the key of the answer to the open call.
    [GeneratedRegex("\"version\": \"([^\"]*)\"")]
    private static partial Regex OpenVersion();

    // As SidecarWriter writes the key.
    [GeneratedRegex("\"serverVersion\": \"([^\"]*)\"")]
    private static partial Regex ServerVersion();
}
