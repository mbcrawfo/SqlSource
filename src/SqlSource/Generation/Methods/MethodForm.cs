using SqlSource.Generation.Repositories;

namespace SqlSource.Generation.Methods;

/// <summary>
/// One form of a query's methods: whether it is synchronous, its name, whether it has a query method, which only a
/// stream's synchronous form, whose collection method is its only method, has not, and for a repository's query the
/// source its methods get their connection from.
/// </summary>
internal readonly record struct MethodForm(
    MethodSynchrony Synchrony,
    string Name,
    bool HasQueryMethod,
    ConnectionSource? Source
);
