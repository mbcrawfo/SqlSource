using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DotNet.Testcontainers.Containers;
using SqlSource.Repository;
using Xunit;

namespace SqlSource.DatabaseTests.TestHarness;

// What the tests of an engine's containers share, one row for each engine: the image they run on, which an environment
// variable can change, the images of the registry, tests/DatabaseTests/TestHarness/pinned-images.txt, the majors that
// the tests pin answers for, the version a server reports, the gates that skip a test on a server whose version it does
// not suit, and the start of a container.  A row holds data and no parser: an engine whose tests need more of the
// version than its major parses Version in a type of its own.
internal sealed class EngineImage
{
    private EngineImage(string engine, string product, string variable, string versionSql, ContainerStartPolicy start)
    {
        Engine = engine;
        Product = product;
        Variable = variable;
        VersionSql = versionSql;
        Start = start;
    }

    public static EngineImage Postgres { get; } =
        new(
            "postgres",
            "PostgreSQL",
            "SQLSOURCE_TESTS_POSTGRES_IMAGE",
            "SELECT split_part(current_setting('server_version'), ' ', 1)",
            ContainerStartPolicy.Once
        );

    public static EngineImage SqlServer { get; } =
        new(
            "sqlserver",
            "SQL Server",
            "SQLSOURCE_TESTS_SQLSERVER_IMAGE",
            "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128))",
            ContainerStartPolicy.AgainAfterSqlServerCrash
        );

    public static EngineImage MySql { get; } =
        new(
            "mysql",
            "MySQL",
            "SQLSOURCE_TESTS_MYSQL_IMAGE",
            // VERSION() leaves out the hotfix part, the fourth number of mysql:9.7.4.1, which this one gives.
            "SELECT @@version_with_update",
            ContainerStartPolicy.Once
        );

    public static EngineImage MariaDb { get; } =
        new("mariadb", "MariaDB", "SQLSOURCE_TESTS_MARIADB_IMAGE", "SELECT VERSION()", ContainerStartPolicy.Once);

    public static IReadOnlyList<EngineImage> All { get; } = [Postgres, SqlServer, MySql, MariaDb];

    // The engine's name in tools/test-scopes.txt and in the registry.
    public string Engine { get; }

    // The name of the engine in a message.
    public string Product { get; }

    // Names another image: CI runs the tests again on the oldest supported server, and the nightly run on each major
    // between it and the default.
    public string Variable { get; }

    // One statement that returns one word, the version the server reports, exactly as the registry records it.
    public string VersionSql { get; }

    public ContainerStartPolicy Start { get; }

    public string Default => OneOf(PinnedImageRole.Default).Image;

    public string Floor => OneOf(PinnedImageRole.Floor).Image;

    public IReadOnlyList<string> Between =>
        [
            .. PinnedImages
                .Repository.Of(Engine)
                .Where(image => image.Role == PinnedImageRole.Between)
                .Select(image => image.Image),
        ];

    // The majors that CI runs and that the tests pin answers for, the floor's and the default's: a realistic case's
    // committed entry, the noise budget and, for PostgreSQL, the forms of a plan.
    public IReadOnlyList<int> RecordedMajors =>
        [MajorOf(OneOf(PinnedImageRole.Floor).Version), MajorOf(OneOf(PinnedImageRole.Default).Version)];

    // The version the registry records for the image, or null for an image it does not name.
    public string? VersionOf(string image) =>
        PinnedImages
            .Repository.Of(Engine)
            .FirstOrDefault(pinned => string.Equals(pinned.Image, image, StringComparison.Ordinal))
            ?.Version;

    // The version the server reports, as VersionSql gives it, compared with the registry's whole and ordinally.
    public async Task<string> ReadVersionAsync(DbDataSource server, CancellationToken token) =>
        Convert.ToString(await TestDatabases.ScalarAsync(server, VersionSql, token), CultureInfo.InvariantCulture)
        ?? throw new InvalidOperationException($"{Product} gave no version for: {VersionSql}");

    // The leading digits of a version: 18 of "18.6", 14 of "14.0.3560.2", 12 of "12.3.4-MariaDB-ubu2404".
    public static int MajorOf(string version)
    {
        var digits = 0;
        while (digits < version.Length && char.IsAsciiDigit(version[digits]))
        {
            digits++;
        }

        return digits > 0
            ? int.Parse(version.AsSpan(0, digits), CultureInfo.InvariantCulture)
            : throw new FormatException($"The version '{version}' does not start with a digit.");
    }

    // The image the tests run on, read each time since a test of the variable sets it.
    public string Image => Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } image ? image : Default;

    // The tag of an image, which for a pinned image names the server's version or update: "postgres:18.6" is "18.6".
    public static string TagOf(string image) => image[(image.LastIndexOf(':') + 1)..];

    // Skips the test on a server before that major, which lacks what the reason names.
    public static void SkipBelow(int server, int major, string reason) => Assert.SkipWhen(server < major, reason);

    // Skips the test on a server whose major is not recorded, where what it pins is not known.
    public void SkipUnlessRecordedMajor(int server, string what) =>
        Assert.SkipUnless(
            RecordedMajors.Contains(server),
            string.Create(
                CultureInfo.InvariantCulture,
                $"{what} are pinned for {Product} {string.Join(" and ", RecordedMajors)} alone."
            )
        );

    // Builds the container and starts it by the row's policy, and returns it started.  Xunit does not dispose a fixture
    // whose start threw, so a container that fails to start is disposed before the exception leaves.  SQL Server's goes
    // through SqlServerStart, which also starts it again when sqlservr crashed (TD-0072).
    public async Task<TContainer> StartAsync<TContainer>(Func<TContainer> build, CancellationToken token)
        where TContainer : IContainer
    {
        return Start switch
        {
            ContainerStartPolicy.Once => (
                await StartOnceAsync(() => new Testcontainer<TContainer>(build()), token)
            ).Container,
            ContainerStartPolicy.AgainAfterSqlServerCrash => await SqlServerStart.StartAsync(build, token),
            _ => throw new InvalidOperationException(
                $"{Product} has the start {Start}, which StartAsync does not know."
            ),
        };
    }

    private PinnedImage OneOf(PinnedImageRole role) =>
        PinnedImages.Repository.Of(Engine).FirstOrDefault(image => image.Role == role)
        ?? throw new InvalidOperationException(
            $"tests/DatabaseTests/TestHarness/pinned-images.txt has no {role} image of the engine '{Engine}'."
        );

    // Builds a container and starts it, once, and disposes it before the exception leaves when the start throws.
    internal static async Task<TStart> StartOnceAsync<TStart>(Func<TStart> build, CancellationToken token)
        where TStart : IStartingContainer
    {
        var container = build();
        try
        {
            await container.StartAsync(token);
            return container;
        }
        catch
        {
            await container.DisposeAsync();
            throw;
        }
    }
}
