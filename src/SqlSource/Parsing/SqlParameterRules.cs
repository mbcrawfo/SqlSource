namespace SqlSource.Parsing;

/// <summary>
/// What a dialect's engine does with the lists and the spellings of parameters.  Every construction of
/// <see cref="SqlDialectRules" /> passes one, so that no dialect is "the rest".
/// </summary>
/// <param name="EmptyListIsNull">
/// Whether a list that no <c>NOT</c> reaches is sent empty as one <c>NULL</c>, which the engine takes where it refuses
/// a subquery.  The list keeps the subquery otherwise.
/// </param>
/// <param name="RestrictsNegatedLists">
/// Whether a list that a <c>NOT</c> reaches may not stand inside an aggregate, a <c>GROUP BY</c> or an
/// <c>OUTPUT</c> clause, as the engine refuses the subquery an empty list is sent as there (<c>SQLSRC127</c>).
/// <see cref="SqlListUses.Places" /> knows T-SQL's aggregates and <c>OUTPUT</c> alone, so an engine that refuses a
/// subquery elsewhere needs its words there too.
/// </param>
/// <param name="WarnsOfParameterSpellings">
/// Whether a parameter written with another letter case than its first spelling is warned of (<c>SQLSRC121</c>),
/// where the engine may compare names by case.
/// </param>
internal readonly record struct SqlParameterRules(
    bool EmptyListIsNull,
    bool RestrictsNegatedLists,
    bool WarnsOfParameterSpellings
);
