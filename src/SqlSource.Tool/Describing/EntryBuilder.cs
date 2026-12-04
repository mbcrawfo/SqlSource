using System;
using System.Collections.Immutable;
using System.Linq;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Planning;

namespace SqlSource.Tool.Describing;

/// <summary>
/// Makes the entry of a sidecar from what the plan, the session and the description each know of a query.
/// </summary>
internal static class EntryBuilder
{
    /// <summary>
    /// The entry.  Its parameters are the query's list in the list's order: the name and the nullability are the
    /// list's, the ordinal is the index, and the type with its source is what the description gives for that name,
    /// compared ignoring case, or null.  Its revision is that of the dialect's engine, asked as a file of the dialect
    /// past a gate: the entry is the dialect's own.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The description holds a parameter that the query's list does not: a bug of the describer.
    /// </exception>
    public static SidecarEntry Build(
        PlannedQuery query,
        SqlDialect dialect,
        string database,
        ServerInfo server,
        QueryDescription description
    )
    {
        var listed = query.Query.Parameters;
        var unknown = description.Parameters.FirstOrDefault(described =>
            SqlParameterName.IndexOf(listed, described.Name.AsSpan()) < 0
        );
        if (unknown is not null)
        {
            throw new InvalidOperationException(
                $"The describer gave the parameter '{unknown.Name}', which the query '{query.Query.Name}' "
                    + "does not have."
            );
        }

        var parameters = ImmutableArray.CreateBuilder<SidecarParameter>(listed.Count);
        for (var ordinal = 0; ordinal < listed.Count; ordinal++)
        {
            var parameter = listed[ordinal];
            var described = Find(description.Parameters, parameter.Name);
            parameters.Add(
                new SidecarParameter(
                    parameter.Name,
                    ordinal,
                    described?.Type,
                    parameter.Nullable,
                    described?.TypeSource
                )
            );
        }

        var engine = SqlDialectName.Canonical(dialect);
        return new SidecarEntry(
            query.Query.Name,
            default,
            query.Hash ?? throw new InvalidOperationException($"The query '{query.Query.Name}' needs no entry."),
            DescriberRevisions.Of(engine, SqlDescribableDialects.GateOf(dialect).On)
                ?? throw new InvalidOperationException($"The tool has no describer for the engine '{engine}'."),
            PackageVersion.Prefix,
            engine,
            database,
            server.Version,
            description.ResultKind,
            description.MatchesTable,
            description.Plan,
            description.TableMatch,
            new EquatableArray<SidecarParameter>(parameters.MoveToImmutable()),
            description.Columns
        );
    }

    private static DescribedParameter? Find(EquatableArray<DescribedParameter> described, string name) =>
        described.FirstOrDefault(parameter => string.Equals(parameter.Name, name, SqlParameterName.Comparison));
}
