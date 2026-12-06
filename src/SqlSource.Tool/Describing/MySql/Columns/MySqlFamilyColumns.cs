using System.Collections.Generic;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.MySql.Types;

namespace SqlSource.Tool.Describing.MySql.Columns;

/// <summary>A column whose wire type the describer does not read.</summary>
/// <param name="Name">The column as the query names it.</param>
/// <param name="WireType">The protocol's name of its type, <c>DOUBLE</c>.</param>
internal sealed record RefusedColumn(string Name, string WireType);

/// <summary>
/// The columns of a sidecar from the definitions a prepare answered: each column's name, its type and the server's
/// nullability, and no origin, identity or computed, which the server's answer alone cannot give.
/// </summary>
internal static class MySqlFamilyColumns
{
    // The protocol's flag of a column that cannot be NULL.
    private const int NotNullFlag = 1;

    /// <summary>The columns, in order, or the first whose type the describer does not read.</summary>
    /// <param name="columns">The definitions of the statement's columns, in order.</param>
    public static Outcome<EquatableArray<SidecarColumn>, RefusedColumn> Build(
        IReadOnlyList<MySqlFamilyColumnDefinition> columns
    )
    {
        var built = new List<SidecarColumn>(columns.Count);
        foreach (var definition in columns)
        {
            var type = MySqlFamilyTypes.FromDefinition(definition);
            if (!type.Succeeded)
            {
                return Outcome<EquatableArray<SidecarColumn>, RefusedColumn>.Failed(
                    new RefusedColumn(definition.Name, type.Failure)
                );
            }

            // Unsafe: the flag is wrong for a computed column of a view, a derived table or a CTE read through an
            // outer join, and under ROLLUP on MariaDB, where the server says not null of a column that holds NULL.
            // The engines stay dark until the gates of unit 2-7 stand in front of this answer.
            var nullable = (definition.Flags & NotNullFlag) == 0;
            built.Add(
                new SidecarColumn(
                    built.Count,
                    definition.Name,
                    type.Value,
                    nullable,
                    SidecarValues.NullableSource.Server,
                    null,
                    null,
                    null
                )
            );
        }

        return Outcome<EquatableArray<SidecarColumn>, RefusedColumn>.Of(new EquatableArray<SidecarColumn>([.. built]));
    }
}
