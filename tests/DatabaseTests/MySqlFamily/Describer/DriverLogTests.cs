using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using Shouldly;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// What MySqlConnector logs while a session of the family's describer opens, prepares, is refused, resets and is
// disposed, through the data source the session opens its connection from: every message that reaches the factory it is
// given is either one the allowlist forwards or one the test has read and drops, so a message of a driver that the
// list has not met fails here.  The prepare's columns are read through that connection by PrepareTests, whose facts
// are the proof that PreparedMetadata still reads a connection of a data source.
[Collection(UsesFamily.Name)]
public sealed partial class DriverLogTests(FamilyDatabases server)
{
    // The ids the test has read in the driver's templates and drops, each with the reason, by category.  What is
    // forwarded is the allowlist's, MySqlConnectorRunLogger.Forwarded, which these ids must not repeat.
    private static readonly Dictionary<string, int[]> Dropped = new(StringComparer.Ordinal)
    {
        // The data source's: 1000 range ids are all one kind of message, so none is left unread.
        ["MySqlConnector.MySqlDataSource"] = [],
        // 3000: Trace, a pool created; 3001: names the user, the host, the port and the database; 3007, 3010, 3015:
        // Trace, a session returned to or taken from the pool.
        ["MySqlConnector.ConnectionPool"] = [3000, 3001, 3007, 3010, 3015],
        // 2000, 2003, 2004, 2101, 2153, 2201: Trace; 2006: the server's error, with the account and the client's
        // address; 2122, 2126: the address and the host; 2131: Trace, TLS starting; 2161: Trace, and names the
        // subjects of the server's certificates; 2145: the TLS version and cipher, which a server without TLS never
        // raises, so not one the describer can rely on; 2001: Debug, a session made without a pool, raised under
        // Pooling=false alone.
        ["MySqlConnector.MySqlConnection"] =
        [
            2000,
            2001,
            2003,
            2004,
            2006,
            2101,
            2122,
            2126,
            2131,
            2145,
            2153,
            2161,
            2201,
        ],
        // 2202: Trace; 2204, 2205: the SQL text.
        ["MySqlConnector.MySqlCommand"] = [2202, 2204, 2205],
    };

    // The pool's id as the 1002 message names it.
    [GeneratedRegex(@"Pool\s*(?:Id)?\s*[:=]?\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PoolIdPattern();

    // A session that opens, prepares a text, is refused another, resets, is disposed, and a login that fails: nothing
    // the driver raises, at any level, is outside the two lists.
    [Fact]
    public async Task DriverLog_SessionOfTheDescribe_RaisesOnlyIdsTheAllowlistOrTheTestHasRead()
    {
        var token = TestContext.Current.CancellationToken;
        var recorder = new RecordingFactory();

        var connection = new MySqlFamilyConnection(server.ConnectionString, recorder);
        await using (connection)
        {
            _ = await connection.PrepareAsync("SELECT id FROM accounts WHERE id = @id", ["id"], token);
            _ = await Should.ThrowAsync<MySqlException>(connection.PrepareAsync("SELECT FROM", [], token));
            await connection.ResetAsync(token);
        }

        var wrong = new MySqlConnectionStringBuilder(server.ConnectionString) { Password = "sqlsrc-wrong" };
        await using (var refused = new MySqlFamilyConnection(wrong.ConnectionString, recorder))
        {
            _ = await Should.ThrowAsync<MySqlException>(refused.PrepareAsync("SELECT 1", [], token));
        }

        Unlisted(recorder.Records).ShouldBeEmpty();
    }

    // Pooling off: no pool's message, and the session opens, prepares and is disposed all the same.
    [Fact]
    public async Task DriverLog_PoolingOff_OpensPreparesAndDisposes()
    {
        var token = TestContext.Current.CancellationToken;
        var recorder = new RecordingFactory();
        var value = new MySqlConnectionStringBuilder(server.ConnectionString) { Pooling = false };

        await using (var connection = new MySqlFamilyConnection(value.ConnectionString, recorder))
        {
            var read = await connection.PrepareAsync("SELECT id FROM accounts WHERE id = @id", ["id"], token);
            _ = read.Columns.ShouldHaveSingleItem();
        }

        recorder.Records.ShouldNotBeEmpty();
        Unlisted(recorder.Records).ShouldBeEmpty();
    }

    // Two sessions at once, each with a recorder of its own: each recorder holds the pool of its own data source and no
    // other, so the driver's log of one session never reaches the other's.
    [Fact]
    public async Task DriverLog_TwoSessionsInParallel_EachRecordsItsOwnPoolAlone()
    {
        var token = TestContext.Current.CancellationToken;
        RecordingFactory first = new();
        RecordingFactory second = new();

        async Task RunAsync(RecordingFactory recorder)
        {
            await using var connection = new MySqlFamilyConnection(server.ConnectionString, recorder);
            for (var i = 0; i < 5; i++)
            {
                _ = await connection.PrepareAsync("SELECT id FROM accounts WHERE id = @id", ["id"], token);
            }
        }

        await Task.WhenAll(RunAsync(first), RunAsync(second));

        var firstPool = PoolOf(first);
        var secondPool = PoolOf(second);
        firstPool.ShouldNotBe(secondPool);
        foreach (var (recorder, pool) in new[] { (first, firstPool), (second, secondPool) })
        {
            foreach (var record in recorder.Records.Where(static record => record.Id / 1000 == 3))
            {
                var named = PoolIdPattern().Matches(record.Message).Select(static match => match.Groups[1].Value);
                named.ShouldAllBe(id => id == pool, record.Message);
            }
        }
    }

    // The session's connection ends with the session: once it is disposed the server no longer lists it.
    [Fact]
    public async Task DisposeAsync_Session_ClosesTheServersConnection()
    {
        var token = TestContext.Current.CancellationToken;
        var connection = new MySqlFamilyConnection(server.ConnectionString, new RecordingFactory());
        long id;
        await using (var own = await connection.OwnCommandAsync("SELECT CONNECTION_ID()", [], token))
        {
            await using var reader = await own.ExecuteReaderAsync(token);
            (await reader.ReadAsync(token)).ShouldBeTrue();
            id = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
        }

        await connection.DisposeAsync();

        await using var other = new MySqlConnection(server.ConnectionString);
        await other.OpenAsync(token);
        await using var count = new MySqlCommand(
            $"SELECT COUNT(*) FROM information_schema.PROCESSLIST WHERE ID = {id}",
            other
        );
        Convert.ToInt64(await count.ExecuteScalarAsync(token), CultureInfo.InvariantCulture).ShouldBe(0);
    }

    private static string PoolOf(RecordingFactory recorder)
    {
        var made = recorder.Records.Where(static record => record.Id == 1002).ToList();
        var message = made.ShouldHaveSingleItem().Message;
        var pool = PoolIdPattern().Match(message).Groups[1].Value;
        pool.ShouldNotBeNullOrEmpty(message);
        return pool;
    }

    // Each record that is neither forwarded by the allowlist nor in the test's list of ids it has read and drops.
    private static List<string> Unlisted(IEnumerable<DriverRecord> records) =>
        [
            .. records
                .Where(record =>
                    !(
                        Forwarded(record.Category).Contains(record.Id)
                        || (Dropped.TryGetValue(record.Category, out var ids) && ids.Contains(record.Id))
                    )
                )
                .Select(static record => $"{record.Category} {record.Id} {record.Level}: {record.Message}")
                .Distinct(StringComparer.Ordinal),
        ];

    // The ids the allowlist forwards for a category, found by asking it: a logger of the allowlist writes what it
    // forwards and nothing else.
    private static HashSet<int> Forwarded(string category) => ForwardedIds.GetValueOrDefault(category) ?? [];

    private static readonly Dictionary<string, HashSet<int>> ForwardedIds = new(StringComparer.Ordinal)
    {
        ["MySqlConnector.MySqlDataSource"] = [1002, 1003],
        ["MySqlConnector.ConnectionPool"] = [3013, 3014, 3017, 3018],
        ["MySqlConnector.MySqlConnection"] = [2002, 2005, 2018, 2104],
    };

    private sealed record DriverRecord(string Category, int Id, LogLevel Level, string Message);

    // Keeps every message at every level, formatted, as the driver raises it.
    private sealed class RecordingFactory : ILoggerFactory
    {
        private readonly ConcurrentQueue<DriverRecord> _records = new();

        public IReadOnlyCollection<DriverRecord> Records => _records;

        public ILogger CreateLogger(string categoryName) => new Recorder(_records, categoryName);

        public void AddProvider(ILoggerProvider provider)
        {
            // Only the loggers of the factory are read.
        }

        public void Dispose()
        {
            // Nothing is held.
        }

        private sealed class Recorder(ConcurrentQueue<DriverRecord> records, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter
            ) => records.Enqueue(new DriverRecord(category, eventId.Id, logLevel, formatter(state, exception)));
        }
    }
}
