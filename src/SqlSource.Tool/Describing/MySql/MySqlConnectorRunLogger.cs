using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using SqlSource.Tool.Logging;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// MySqlConnector's own log, forwarded into the run's log as <c>mysql.driver</c> and <c>mariadb.driver</c> events, for
/// a run that has a log.
/// </summary>
/// <remarks>
/// <para>
/// What is written is an allowlist of event ids, not a level: a message is forwarded only when its category lists its
/// id, and every other message is dropped before it is formatted.  The list was read from the message templates of
/// MySqlConnector 3.0.0 and holds the ids whose message is a number, a version, a boolean or a fixed text.  So a
/// message that a later MySqlConnector adds is dropped until someone reads it, and a test fails on any other version
/// until the list is read again.  The ids are written as numbers, with the name of MySqlConnector's <c>EventIds</c>
/// beside each, since that type is internal.
/// </para>
/// <para>
/// Left out: <c>3001</c>, which is the connection string, with the user, the host, the port and the database;
/// <c>2122</c> and <c>2126</c>, which name the address and the host; <c>2006</c>, which holds the server's error, whose
/// text names the account and the client's address; <c>2204</c> and <c>2205</c>, which are the SQL text; and every
/// other id, so the whole category of MySqlConnector's commands, and every message at Trace.  Trace is never
/// forwarded, a category with no listed id is never enabled, and a scope is not kept.
/// </para>
/// <para>
/// An exception is written as its type alone: its message is the server's or the socket's text, which can name the
/// endpoint, an account or a database.  The log the describer is given removes each whole form of the connection's
/// value from a message, and its passwords where they stand as tokens or as a password key's value, and no other part
/// of it, as <c>docs/tech-debt/TD-0034</c> says.
/// </para>
/// </remarks>
/// <param name="log">The describer's log.  It is the run's, and is not closed here.</param>
internal sealed class MySqlConnectorRunLogger(IRunLog log) : ILoggerFactory
{
    /// <summary>The name of the event, before the engine the describer's log puts in front of it.</summary>
    public const string EventName = "driver";

    /// <summary>
    /// The version of MySqlConnector that <see cref="Forwarded" /> was read from, as
    /// <see cref="MySqlFamilyConnection.DriverVersion" /> gives it.
    /// </summary>
    public const string WrittenFor = "3.0.0";

    // The ids forwarded, by the category that writes them, each with the name MySqlConnector's EventIds gives it.
    // Internal for the driver's log test, which holds every other id the driver raises against it.
    internal static readonly Dictionary<string, HashSet<int>> Forwarded = new(StringComparer.Ordinal)
    {
        // The data source's making, with its id and its pool's.
        ["MySqlConnector.MySqlDataSource"] = [1002, 1003],
        // A pool's clearing, its disposing, a session it cleans up and a new one.
        ["MySqlConnector.ConnectionPool"] = [3013, 3014, 3017, 3018],
        // A connection's resetting, its reset, the closing of its socket, and its connecting, with the server's
        // version, the connection's id and its capabilities.
        ["MySqlConnector.MySqlConnection"] = [2002, 2005, 2018, 2104],
    };

    private static readonly HashSet<int> None = [];

    /// <summary>The driver's factory, or null when the log keeps nothing and so the driver need not log.</summary>
    /// <param name="log">The describer's log.</param>
    public static ILoggerFactory? For(IRunLog log) => log.Writes ? new MySqlConnectorRunLogger(log) : null;

    public ILogger CreateLogger(string categoryName) =>
        new Category(log, categoryName, Forwarded.GetValueOrDefault(categoryName, None));

    public void AddProvider(ILoggerProvider provider)
    {
        // The log of the run is the one place the driver's messages go.
    }

    public void Dispose()
    {
        // The log is the run's, and the run closes it.
    }

    private sealed class Category(IRunLog log, string category, HashSet<int> ids) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => NoScope.Instance;

        public bool IsEnabled(LogLevel logLevel) =>
            ids.Count != 0 && logLevel != LogLevel.None && logLevel >= LogLevel.Debug;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            if (!IsEnabled(logLevel) || !ids.Contains(eventId.Id))
            {
                return;
            }

            log.Write(
                EventName,
                new("category", category),
                new("level", LevelOf(logLevel)),
                new("eventId", eventId.Id),
                new("message", formatter(state, exception)),
                new("exception", exception?.GetType().FullName)
            );
        }

        private static string LevelOf(LogLevel level) =>
            level switch
            {
                LogLevel.Debug => "debug",
                LogLevel.Information => "information",
                LogLevel.Warning => "warning",
                LogLevel.Error => "error",
                LogLevel.Critical => "critical",
                LogLevel.Trace or LogLevel.None => throw new ArgumentOutOfRangeException(
                    nameof(level),
                    level,
                    "Not a level that is forwarded."
                ),
                _ => throw UnexpectedEnumValueException.Of(level),
            };
    }

    private sealed class NoScope : IDisposable
    {
        public static NoScope Instance { get; } = new();

        public void Dispose()
        {
            // A scope holds nothing.
        }
    }
}
