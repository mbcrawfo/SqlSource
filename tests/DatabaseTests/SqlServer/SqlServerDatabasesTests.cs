using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using Xunit;
using Xunit.Sdk;

namespace SqlSource.DatabaseTests.SqlServer;

// The container itself: the image the variable names, pinned to its update and to the build the registry records, the
// database of the fixtures with its schema applied, the table of the types of SQL Server 2025 made by the server's
// major, and the skips by that major.
[Collection(UsesSqlServer.Name)]
public sealed class SqlServerDatabasesTests(SqlServerDatabases sqlServer)
{
    // A tag that names a cumulative update, with a GDR over it or not, and the Ubuntu it runs on.
    private const string PinnedTag = @"^\d{4}-CU\d+(-GDR\d+)?-ubuntu-\d+\.\d+$";

    [Fact]
    public async Task ConnectionString_OfTheContainer_OpensTheFixtureDatabase()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(sqlServer.ConnectionString);
        await connection.OpenAsync(token);
        await using var command = new SqlCommand(
            "SELECT DB_NAME(), OBJECT_ID('billing.invoices'), OBJECT_ID('dbo.user_orders')",
            connection
        );

        await using var reader = await command.ExecuteReaderAsync(token);

        (await reader.ReadAsync(token)).ShouldBeTrue();
        reader.GetString(0).ShouldBe(SqlServerDatabases.Database);
        (await reader.IsDBNullAsync(1, token)).ShouldBeFalse();
        (await reader.IsDBNullAsync(2, token)).ShouldBeFalse();
    }

    // The table of json and vector is made on SQL Server 2025, major 17, and later, and never on an earlier major.
    [Fact]
    public async Task InitializeAsync_NewTypes_OnlyOn2025()
    {
        await using var source = sqlServer.SourceOf(SqlServerDatabases.AppDatabase);
        await using var command = source.CreateCommand("SELECT OBJECT_ID('dbo.new_types')");

        var made = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);

        (made is not DBNull).ShouldBe(sqlServer.Major >= 17);
    }

    [Fact]
    public void Image_OfTheRun_IsPinnedInTheRegistry() =>
        EngineImage.SqlServer.VersionOf(EngineImage.SqlServer.Image).ShouldNotBeNull();

    [Fact]
    public void Image_OfTheRun_IsTheVariablesValueOrTheDefault()
    {
        var named = Environment.GetEnvironmentVariable(EngineImage.SqlServer.Variable);

        EngineImage.SqlServer.Image.ShouldBe(string.IsNullOrEmpty(named) ? EngineImage.SqlServer.Default : named);
    }

    [Fact]
    public async Task Server_OfTheImage_IsTheBuildTheRegistryRecords()
    {
        var build = await sqlServer.ScalarAsync("SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128))");

        build.ShouldBe(EngineImage.SqlServer.VersionOf(EngineImage.SqlServer.Image));
        sqlServer.Version.ShouldBe(build);
    }

    // The build of 2025 is 17.0.5015.4: the major is the build's first number.
    [Fact]
    public void Major_OfTheRun_IsTheMajorOfTheImagesBuild() =>
        sqlServer.Major.ShouldBe(
            int.Parse(
                EngineImage.SqlServer.VersionOf(EngineImage.SqlServer.Image)!.Split('.')[0],
                CultureInfo.InvariantCulture
            )
        );

    // Every image of the registry, and so the one the tests run, names its cumulative update.  A bare year or -latest
    // moves to each new update unseen; see tests/DatabaseTests/SqlServer/README.md.
    [Fact]
    public void RegistryImages_EveryOne_IsPinnedAndNotLatest()
    {
        foreach (
            var image in (string[])
                [EngineImage.SqlServer.Default, EngineImage.SqlServer.Floor, .. EngineImage.SqlServer.Between]
        )
        {
            EngineImage.TagOf(image).ShouldMatch(PinnedTag);
        }
    }

    [Fact]
    public void SkipBelow_OfTheContainer_AsksTheServersMajor()
    {
        Should.NotThrow(() => sqlServer.SkipBelow(sqlServer.Major, "a reason"));
        _ = Should.Throw<SkipException>(() => sqlServer.SkipBelow(sqlServer.Major + 1, "a reason"));
    }
}
