using SqlSource.Parsing;

namespace SqlSource.Tool.Describing.Describers;

/// <summary>
/// One query to describe.
/// </summary>
/// <param name="Name">The query's name.</param>
/// <param name="Sql">The sample SQL: the query with each token's default in the token's place.</param>
/// <param name="Parameters">The query's parameter list, each with the type and the nullability it declares.</param>
/// <param name="DialectChoice">
/// The dialect, options and server version its file was read by: a describer that lexes <paramref name="Sql" /> does
/// so by <c>SqlDialectRules.For</c> of it.
/// </param>
internal sealed record DescribeRequest(
    string Name,
    string Sql,
    EquatableArray<SqlQueryParameter> Parameters,
    SqlDialectChoice DialectChoice
);
