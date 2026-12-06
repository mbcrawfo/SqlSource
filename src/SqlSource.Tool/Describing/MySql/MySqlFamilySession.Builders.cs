using System;
using System.Collections.Generic;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql.Statements;
using SqlSource.Tool.Describing.MySql.Types;

namespace SqlSource.Tool.Describing.MySql;

// What a describe makes of the answer, and reads no state of the session.
internal sealed partial class MySqlFamilySession
{
    // A parameter of the list with its type: declared, when its marker declares one; otherwise the type that the
    // definitions at its uses vote for, a use with no context left out, since the server types it with a filler.  No
    // use that votes, or one whose definition the describer does not read, is SQLSRC226, and two that differ in any
    // member of their records, the length and the sign included, are SQLSRC262: choosing between them would be a
    // guess.
    private static Outcome<DescribedParameter, DescribeFailure> DescribedOf(
        DescribeRequest request,
        SqlQueryParameter parameter,
        MySqlType? declared,
        IReadOnlyList<ParameterUse> uses,
        IReadOnlyList<MySqlFamilyColumnDefinition> definitions,
        char prefix
    )
    {
        if (declared is not null)
        {
            return Outcome<DescribedParameter, DescribeFailure>.Of(
                new DescribedParameter(parameter.Name, declared, SidecarValues.TypeSource.Declared)
            );
        }

        var written = prefix + parameter.Name;
        var voted = new List<MySqlType>();
        for (var index = 0; index < uses.Count; index++)
        {
            var use = uses[index];
            if (use.HasNoContext || !string.Equals(use.Name, parameter.Name, SqlParameterName.Comparison))
            {
                continue;
            }

            var type = MySqlFamilyTypes.FromDefinition(definitions[index]);
            if (!type.Succeeded)
            {
                return Outcome<DescribedParameter, DescribeFailure>.Failed(
                    MySqlFamilyErrors.NoParameterType(request, written)
                );
            }

            voted.Add(type.Value);
        }

        if (voted.Count == 0)
        {
            return Outcome<DescribedParameter, DescribeFailure>.Failed(
                MySqlFamilyErrors.NoParameterType(request, written)
            );
        }

        var first = voted[0];
        if (voted.Find(type => type != first) is { } second)
        {
            return Outcome<DescribedParameter, DescribeFailure>.Failed(
                MySqlFamilyErrors.UsesDisagree(request, written, first, second)
            );
        }

        return Outcome<DescribedParameter, DescribeFailure>.Of(
            new DescribedParameter(parameter.Name, first, SidecarValues.TypeSource.Inferred)
        );
    }

    // A member of the answer that a prepare without an error holds.
    private static T Answered<T>(T? member, string name)
        where T : class =>
        member ?? throw new InvalidOperationException($"The answer to 'prepare' holds no {name} and no error.");
}
