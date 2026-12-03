using System;
using System.Collections.Generic;
using System.Data.Common;

namespace SqlSource.DatabaseTests.TestHarness.SyncAsync;

// What the scenario files of both engines share: the setups they use most and the scenario named
// "<Host>.<Method>: <what>".
internal static class ScenarioCalls
{
    public static Setup Open { get; } = new();

    public static Setup Closed { get; } = Open.WhenClosed;

    public static Setup InTransaction { get; } = Open.WhenInTransaction;

    // A transaction the caller began on the connection and did not pass, which SqlClient refuses the command for.
    public static Setup TransactionNotPassed { get; } = InTransaction with { PassTransaction = false };

    // A transaction the caller began and rolled back before the call, which the method refuses.
    public static Setup CompletedTransaction { get; } = new(Transaction: CallerTransaction.Completed);

    // A setup that writes, on a copy of the seed, and records the tables.
    public static Setup Writes(params string[] tables) => new(Writes: true, Tables: tables);

    public static Scenario Of(
        Type host,
        string method,
        ScenarioTag tag,
        string what,
        Setup setup,
        object? parameters = null,
        IReadOnlyDictionary<string, string>? tokens = null
    ) => new($"{host.Name}.{method}: {what}", host, method, MethodKind.Query, tag, setup, parameters, tokens);

    // A call of the collection method, "<Host>.<Method>, collection: <what>", which a query's method of the same name
    // overloads.
    public static Scenario OfCollection(
        Type host,
        string method,
        ScenarioTag tag,
        string what,
        Setup setup,
        object items,
        Func<DbConnection, DbDataSource, object>? instance = null
    ) =>
        new(
            $"{host.Name}.{method}, collection: {what}",
            host,
            method,
            MethodKind.Collection,
            tag,
            setup,
            items,
            Instance: instance
        );

    // An Ordinary call on an open connection and the same call on a closed one.
    public static IEnumerable<Scenario> OpenAndClosed(
        Type host,
        string method,
        object? parameters = null,
        IReadOnlyDictionary<string, string>? tokens = null
    ) =>
        [
            Of(host, method, ScenarioTag.Ordinary, "open", Open, parameters, tokens),
            Of(host, method, ScenarioTag.Ordinary, "closed", Closed, parameters, tokens),
        ];
}
