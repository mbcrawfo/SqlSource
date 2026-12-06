using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Testing.Fixtures;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// The fixture cases of the engine's describer against a real server: describing a case's query.sql gives the entry of
// its expected.json.  With SQLSOURCE_RECORD_FIXTURES set it writes the case's capture.json and expected.json and
// compares nothing: tools/record-fixtures.sh runs it so, for mysql and for mariadb.  The cases are in the repository,
// in tests/SqlSource.Tool.Tests/Fixtures/Describers/<engine>, where the tool's tests replay them with no database.
[Collection(UsesFamily.Name)]
public sealed class FixtureCasesTests(FamilyDatabases server)
{
    private static readonly IReadOnlyList<FixtureCase> Found = FixtureCases.InFolder(FamilyDatabases.Fixtures.Folder);

    public static TheoryData<string> Cases => [with(Found.Select(static found => found.Name))];

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task DescribeAsync_Case_GivesTheExpectedEntry(string name) =>
        await FixtureCaseRuns.ShouldDescribeOrRecordAsync(
            Found.Single(found => found.Name == name),
            FamilyDatabases.EngineName,
            static _ => new MySqlFamilyDescriber(FamilyDatabases.Dialect),
            server.ConnectionString
        );
}
