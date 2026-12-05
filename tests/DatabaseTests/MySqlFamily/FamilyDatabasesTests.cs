using System;
using System.Threading.Tasks;
using MySqlConnector;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Parsing;
using Xunit;
using Xunit.Sdk;

namespace SqlSource.DatabaseTests.MySqlFamily;

// The container itself, in each project of the family: the database of the fixtures, the server its image's tag names,
// the version the driver reads from the handshake, the image the variable names and the skips by the server's version.
[Collection(UsesFamily.Name)]
public sealed class FamilyDatabasesTests(FamilyDatabases server)
{
    // The server that started is the one the registry records for the run's image, the variable's or the default: a
    // fixture that started another image would fail here.
    [Fact]
    public async Task ConnectionString_OfTheContainer_OpensTheFixtureDatabaseOfTheRunsImage()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = new MySqlConnection(server.ConnectionString);
        await connection.OpenAsync(token);
        await using var database = new MySqlCommand("SELECT DATABASE()", connection);
        await using var version = new MySqlCommand(FamilyDatabases.Images.VersionSql, connection);

        (await database.ExecuteScalarAsync(token)).ShouldBe(FamilyDatabases.Database);
        (await version.ExecuteScalarAsync(token)).ShouldBe(
            FamilyDatabases.Images.VersionOf(FamilyDatabases.Images.Image)
        );
    }

    // The tag's form, the registry's version, the tag's major, minor and patch, and the engine: see ImageProblems.
    [Fact]
    public void ImageProblems_OfTheServer_AreNone() => server.ImageProblems.ShouldBeEmpty();

    // The driver reads its version from the handshake, which MariaDB before 11.0 prefixes with `5.5.5-`, as MariaDB's
    // floor does.
    [Fact]
    public async Task ServerVersion_OfTheConnection_IsTheVersionTheServerReports()
    {
        await using var connection = new MySqlConnection(server.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        MySqlFamilyVersion.Parse(connection.ServerVersion).ShouldBe(MySqlFamilyVersion.Parse(server.Version));
    }

    [Fact]
    public void Image_OfTheRun_IsTheVariablesValueOrTheDefault()
    {
        var named = Environment.GetEnvironmentVariable(FamilyDatabases.Images.Variable);

        FamilyDatabases.Images.Image.ShouldBe(string.IsNullOrEmpty(named) ? FamilyDatabases.Images.Default : named);
    }

    // The fixture's dialect, which chooses the describer and the flavour, is that of the server it starts.
    [Fact]
    public void Dialect_OfTheFixture_IsTheServersEngine() =>
        FamilyDatabases.Dialect.ShouldBe(
            MySqlFamilyVersion.Parse(server.Version).IsMariaDb ? SqlDialect.MariaDb : SqlDialect.MySql
        );

    [Fact]
    public void SkipBelow_OfTheContainer_AsksTheServersMajorAndMinor()
    {
        Should.NotThrow(() => server.SkipBelow(server.Major, server.Minor, "a reason"));
        _ = Should.Throw<SkipException>(() => server.SkipBelow(server.Major, server.Minor + 1, "a reason"));
        _ = Should.Throw<SkipException>(() => server.SkipBelow(server.Major + 1, 0, "a reason"));
    }
}
