using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using DotNet.Testcontainers.Containers;
using Xunit;

namespace SqlSource.DatabaseTests.TestHarness;

// One MySQL or MariaDB for every test of the project's collection, which MySqlContainer and MariaDbContainer make, and
// which the project's subclass of one of those supplies with its driver's factory, its image and its databases, each
// made once.  A base, where PostgresContainer and SqlServerContainer are copies, since the two engines share a driver
// and a protocol: what differs is the five members MySqlContainer and MariaDbContainer give.  Testcontainers removes
// the container when the tests end, and its reaper does when the process is killed.
public abstract class MySqlFamilyContainer(DbProviderFactory factory, string image) : IAsyncLifetime
{
    // Set by InitializeAsync, which starts it through EngineImage.
    private IDatabaseContainer? _container;

    private string _database = "";

    // The databases to build on a server of that major and minor, in order: each its name and the scripts to run on
    // it, in order.  The first is the container's default database, the one ConnectionString, ExecuteAsync and
    // ScalarAsync use.  Called once, when the container has started.  The minor counts, since MariaDB's lines differ
    // within a major, as 11.4 and 11.8 do.
    protected abstract IReadOnlyList<(string Name, IReadOnlyList<string> Scripts)> DatabasesOf(int major, int minor);

    // The version the server reports, the engine's VersionSql answer, read once when the container has started, before
    // DatabasesOf is called: "9.7.4.1" on mysql:9.7.4.1, "12.3.4-MariaDB-ubu2404" on mariadb:12.3.4.
    public string Version { get; private set; } = "";

    // The server's major version, the leading digits of Version.
    public int Major { get; private set; }

    // The server's minor version, the second number of Version.
    public int Minor { get; private set; }

    // Of the default database.
    public string ConnectionString => ConnectionStringOf(_database);

    // Of the named database of the container, with the driver's defaults: no key is added to the module's string.
    public string ConnectionStringOf(string database) =>
        TestDatabases.ConnectionStringOf(Container.GetConnectionString(), database);

    // A data source of the named database of the container, which the caller disposes.
    public DbDataSource SourceOf(string database) => factory.CreateDataSource(ConnectionStringOf(database));

    // Runs one statement of the test's own on the default database.
    public async Task ExecuteAsync(string sql)
    {
        await using var source = SourceOf(_database);
        await TestDatabases.ExecuteAsync(source, sql, TestContext.Current.CancellationToken);
    }

    // One value from the server, on the default database.
    public async Task<object?> ScalarAsync(string sql)
    {
        await using var source = SourceOf(_database);
        return await TestDatabases.ScalarAsync(source, sql, TestContext.Current.CancellationToken);
    }

    // Each way the server is not the one its image's tag names, one line each, and none for the right server.
    public IReadOnlyList<string> ImageProblems =>
        MySqlFamilyVersion.ProblemsOf(Engine, image, Version, PinnedTag, ServesMariaDb);

    // Makes the image ready before the container is built: nothing for an image that is pulled.  A container whose
    // image this throws for is never started.
    protected virtual Task PrepareImageAsync(CancellationToken token) => Task.CompletedTask;

    // Runs once every database of DatabasesOf is built, on a source of the module's own database, for a subclass that
    // makes more of them.  A container whose call of this throws is removed.
    protected virtual Task BuiltAsync(DbDataSource server, CancellationToken token) => Task.CompletedTask;

    // Skips the test on a server before that major and minor, which lacks what the reason names.
    public void SkipBelow(int major, int minor, string reason) =>
        Assert.SkipWhen(new MySqlFamilyVersion(Major, Minor, 0, ServesMariaDb).IsBelow(major, minor), reason);

    // Skips the test on a server whose major is not recorded, where what it pins is not known.
    public void SkipUnlessRecordedMajor(string what) => Engine.SkipUnlessRecordedMajor(Major, what);

    // The engine's row of images.
    private protected abstract EngineImage Engine { get; }

    // The engine's folder of end-to-end databases.
    private protected abstract EndToEndEngine Files { get; }

    // The form of the engine's tags, MySqlFamilyVersion.MySqlTag or MariaDbTag.
    private protected abstract string PinnedTag { get; }

    // Whether the engine's server reports itself as MariaDB.
    private protected abstract bool ServesMariaDb { get; }

    // The engine's container on that image, built and not started.
    private protected abstract IDatabaseContainer Build(string image);

    public async ValueTask InitializeAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await PrepareImageAsync(token);

        // The server's source uses the module's own database, so that every database of the subclass is made by
        // CREATE DATABASE.
        _container = await Engine.StartAsync(() => Build(image), token);
        try
        {
            await using var server = factory.CreateDataSource(_container.GetConnectionString());
            Version = await Engine.ReadVersionAsync(server, token);
            Major = EngineImage.MajorOf(Version);
            Minor = MySqlFamilyVersion.Parse(Version).Minor;
            var databases = DatabasesOf(Major, Minor);
            _database = TestDatabases.DefaultOf(databases, GetType());
            await TestDatabases.BuildAsync(server, Files, databases, SourceOf, token);
            await BuiltAsync(server, token);
        }
        catch
        {
            // The container has started, so it is removed here and not left to xunit or to the reaper.
            await _container.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private IDatabaseContainer Container =>
        _container ?? throw new InvalidOperationException("The container has not started.");
}
