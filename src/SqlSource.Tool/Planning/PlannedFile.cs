using SqlSource.Parsing;

namespace SqlSource.Tool.Planning;

/// <summary>
/// One <c>.sql</c> file that a type of the run claims.
/// </summary>
/// <param name="Path">The full path, as the project lists it.</param>
/// <param name="NormalizedPath">The path in the form <c>SqlPath.Normalize</c> gives, which is what is compared.</param>
/// <param name="ProjectPath">The full path of the project it is planned under: the first that claims it.</param>
/// <param name="DialectChoice">
/// The dialect, options and server version it was read by.  Its queries are hashed, sent and written with the whole
/// choice; its <c>Dialect</c> is what asks an engine.
/// </param>
/// <param name="State">Whether its queries can be described.</param>
/// <param name="Queries">Its queries, in the file's order.  Every one, whatever the filters of the run.</param>
/// <param name="Claims">Every attribute that claims it, in the order of the projects and then of their claims.</param>
internal sealed record PlannedFile(
    string Path,
    string NormalizedPath,
    string ProjectPath,
    SqlDialectChoice DialectChoice,
    PlannedFileState State,
    EquatableArray<PlannedQuery> Queries,
    EquatableArray<FileClaim> Claims
);
