using SqlSource.Diagnostics;
using SqlSource.Generation.Paths;
using SqlSource.Parsing;

namespace SqlSource.Generation;

/// <summary>
/// One <c>.sql</c> file that a type claims, parsed.
/// </summary>
/// <param name="NormalizedPath">The path in the form <see cref="SqlPath.Normalize" /> gives.</param>
/// <param name="FileName">The file's name with its extension.</param>
/// <param name="Queries">The file's queries, in file order.  Empty when <paramref name="Errors" /> is not.</param>
/// <param name="Errors">The file's problems, located in the file.</param>
/// <param name="Warnings">
/// What the file does that the parser warns of, located in the file.  Empty when <paramref name="Errors" /> is not.
/// </param>
/// <param name="DialectChoice">
/// The dialect, options and server version the file was read by.  Its <c>Dialect</c> is what asks an engine; the whole
/// choice is what the query's hash takes.
/// </param>
internal sealed record ParsedSqlFile(
    string NormalizedPath,
    string FileName,
    EquatableArray<SqlQuery> Queries,
    EquatableArray<DiagnosticInfo> Errors,
    EquatableArray<DiagnosticInfo> Warnings,
    SqlDialectChoice DialectChoice
);
