namespace SqlSource.Parsing;

/// <summary>
/// The outcome of parsing one <c>.sql</c> file.
/// </summary>
/// <param name="Blocks">The file's queries.  Empty when <paramref name="Errors" /> is not.</param>
/// <param name="Errors">The problems found, ordered by position.</param>
/// <param name="Warnings">
/// The warnings found, ordered by position.  Empty when <paramref name="Errors" /> is not.
/// </param>
/// <param name="DialectChoice">
/// The dialect, options and server version the file was read by: those it was given, or those its <c>-- dialect:</c>
/// marker names, with nothing the dialect does not take.
/// </param>
internal sealed record SqlFileParseResult(
    EquatableArray<SqlBlock> Blocks,
    EquatableArray<SqlParseError> Errors,
    EquatableArray<SqlParseError> Warnings,
    SqlDialectChoice DialectChoice
);
