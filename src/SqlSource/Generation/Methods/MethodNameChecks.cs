using System;
using System.Collections.Generic;
using System.Linq;
using SqlSource.Diagnostics;
using SqlSource.Generation.Emitting;
using SqlSource.Generation.Models;
using SqlSource.Generation.Placement;
using SqlSource.Generation.Repositories;
using SqlSource.Settings;

namespace SqlSource.Generation.Methods;

/// <summary>
/// What takes the name of a query's method or of a type's interface, as <c>SQLSRC274</c>, <c>SQLSRC275</c> and
/// <c>SQLSRC035</c> say it: the type, its type parameters, members and nested classes, the extension class,
/// <c>DbConnection</c>'s members, the interface, the source of a repository's connection, and the finalizer.  It reads
/// no state of a plan.
/// </summary>
internal static class MethodNameChecks
{
    private const string FinalizeName = "Finalize";

    /// <summary>
    /// What of the type takes the interface's name, as SQLSRC035 says it, or null: a type parameter of the type or of
    /// a type it is nested in, which a member beside it cannot be named as, or the type it is nested in, which a member
    /// of it cannot be named as (CS0542).
    /// </summary>
    public static string? TakenInTheType(TargetType type, string name)
    {
        for (var index = 0; index < type.Types.Count; index++)
        {
            if (HasTypeParameter(type.Types[index].TypeParameters, name))
            {
                return "the type parameter " + name + " of " + DisplayNameOf(type, index);
            }
        }

        var container = type.Types.Count - 2;
        return container >= 0 && string.Equals(type.Types[container].ValueName, name, StringComparison.Ordinal)
            ? "the containing type " + DisplayNameOf(type, container)
            : null;
    }

    /// <summary>
    /// What a token of the name would hide of the source, as SQLSRC275 says it: the primary-constructor parameter that
    /// gives the connection or holds the factory that does, or the type a static member, or a static holder, is reached
    /// through.  Null when it hides nothing.
    /// </summary>
    public static string? HiddenSourceReason(ConnectionSource? source, string name)
    {
        if (source?.LeadingName is not { } leadingName || !string.Equals(leadingName, name, StringComparison.Ordinal))
        {
            return null;
        }

        if (source.Member == CandidateMember.Parameter)
        {
            return "the primary-constructor parameter '"
                + leadingName
                + "', which gives the repository methods of '"
                + source.TypeName
                + "' their connection";
        }

        var through =
            source.HolderMember == CandidateMember.Parameter ? "the primary-constructor parameter '" : "the type '";
        return through
            + leadingName
            + "', through which the repository methods of '"
            + source.TypeName
            + "' reach their connection '"
            + source.MemberName
            + "'";
    }

    /// <summary>
    /// What SQLSRC274 says takes the name of a repository's method that is its source's, or its source's holder's: a
    /// member of a base type or a parameter, which the method would hide from itself.  A member of the type's own is
    /// found as any member is.
    /// </summary>
    public static string? FindTakenBySource(ConnectionSource? source, string name)
    {
        if (source is null)
        {
            return null;
        }

        if (string.Equals(source.MemberName, name, StringComparison.Ordinal))
        {
            return "the repository methods of '" + source.TypeName + "' get their connection from '" + name + "'";
        }

        return string.Equals(source.HolderName, name, StringComparison.Ordinal)
            ? "the repository methods of '" + source.TypeName + "' get their connection through '" + name + "'"
            : null;
    }

    /// <summary>
    /// SQLSRC274 for each form of the query that is a method named Finalize with no argument, on the type or in a
    /// nested class, which the compiler takes for the type's finalizer (CS0465), except a form that something took the
    /// name of already, which has its one SQLSRC274.  Only a synchronous repository method can be one: every other
    /// method has the connection or the cancellation token as an argument.
    /// </summary>
    public static List<DiagnosticInfo> FindFinalizeProblems(
        SqlQuery query,
        List<MethodForm> forms,
        HashSet<MethodForm> taken,
        MethodInput? input,
        MethodHost host
    )
    {
        var problems = new List<DiagnosticInfo>();
        if (host.Location == MemberLocation.ExtensionClass)
        {
            return problems;
        }

        var tokens = MethodWriter.GetTokens(query.Segments);
        foreach (var form in forms)
        {
            if (
                form.HasQueryMethod
                && !taken.Contains(form)
                && string.Equals(form.Name, FinalizeName, StringComparison.Ordinal)
                && !new MethodArguments(input, tokens, streams: false, form.Source is null, synchrony: form.Synchrony)
                    .GetEnumerator()
                    .MoveNext()
            )
            {
                problems.Add(
                    DiagnosticInfo.Create(
                        SqlDiagnostics.MethodNameTaken,
                        query.NameLocation,
                        query.Name,
                        form.Name,
                        "object.Finalize has that signature, and a method of the type with no argument that is named "
                            + "so is taken for the type's finalizer"
                    )
                );
            }
        }

        return problems;
    }

    /// <summary>
    /// What takes the name of a method of the type, as SQLSRC274 says it, or null when nothing does: by where the
    /// method goes.  Another method of the same class is looked for once every query is planned.
    /// </summary>
    public static string? FindTakenReason(
        MethodsInput input,
        string name,
        MethodHost host,
        HashSet<(string? NestedClass, string Name)> written,
        IReadOnlyList<NestedClassPlacement> nestedClasses
    )
    {
        var type = input.Type.Type.Type;
        return host.Location switch
        {
            MemberLocation.ExtensionClass => FindTakenInExtensionClass(type, name),
            MemberLocation.Class => FindTakenOnType(type, name, written, nestedClasses),
            // The nested class's own name is SQLSRC009, from the placement.  A member of the type is hidden there.
            MemberLocation.NestedClass => written.Contains((host.NestedClass, name))
                ? "the class of the queries '"
                    + host.NestedClass
                    + "' of '"
                    + TypeModels.ClaimingTypeOf(type).Name
                    + "' has a constant or method of that name"
                : null,
            _ => throw UnexpectedEnumValueException.Of(host.Location),
        };
    }

    private static string? FindTakenInExtensionClass(TargetType type, string name)
    {
        if (string.Equals(name, type.Name + MethodPlanner.ExtensionsSuffix, StringComparison.Ordinal))
        {
            return "the class that holds the method has that name";
        }

        return
            SortedSearch.IndexOf(DbConnectionMembers.Names, name, static member => member, StringComparer.Ordinal) >= 0
            ? "DbConnection has a member of that name, which a call on a connection finds before the method"
            : null;
    }

    private static string? FindTakenOnType(
        TargetType type,
        string name,
        HashSet<(string? NestedClass, string Name)> written,
        IReadOnlyList<NestedClassPlacement> nestedClasses
    )
    {
        // The type by its full name, so that two types of one name that claim one file each report their own.
        var typeName = TypeModels.ClaimingTypeOf(type).Name;
        if (string.Equals(name, type.Name, StringComparison.Ordinal))
        {
            return "it is the name of the type '" + typeName + "' that holds the method";
        }

        if (HasTypeParameter(type.Types[type.Types.Count - 1].TypeParameters, name))
        {
            return "'" + typeName + "' has a type parameter of that name";
        }

        if (SortedSearch.IndexOf(type.TakenNames, name, static member => member, StringComparer.Ordinal) >= 0)
        {
            return "'" + typeName + "' has a member of that name";
        }

        if (written.Contains((null, name)))
        {
            return "the query '" + name + "' of '" + typeName + "' has a constant or method of that name";
        }

        return nestedClasses.Any(nestedClass => string.Equals(nestedClass.Name, name, StringComparison.Ordinal))
            ? "'" + typeName + "' has a nested class of that name"
            : null;
    }

    /// <summary>
    /// The reason, as SQLSRC274 says it, that a repository's public method on the type cannot have the name of the
    /// type's interface, which holds it too, and whose member cannot be named as it is (CS0542), or null.
    /// </summary>
    public static string? FindTakenByInterface(
        TargetType type,
        string? interfaceName,
        ConnectionSource? source,
        MethodHost host,
        string name
    ) =>
        source is not null
        && host is { Location: MemberLocation.Class, Accessibility: Visibility.Public }
        && string.Equals(name, interfaceName, StringComparison.Ordinal)
            ? "it is the name of the interface '" + InterfaceDisplayName(type, name) + "' that holds the method"
            : null;

    // The interface in full, as a diagnostic names it: beside the type, with the type's type parameters.
    private static string InterfaceDisplayName(TargetType type, string name)
    {
        var last = type.Types.Count - 1;
        var container = last > 0 ? DisplayNameOf(type, last - 1) : type.NamespaceValue;
        return (container.Length > 0 ? container + "." : "") + name + type.Types[last].TypeParameters;
    }

    // The type of the index and those it is nested in, as a diagnostic names them: App.Outer<U>.
    private static string DisplayNameOf(TargetType type, int index)
    {
        var name = type.NamespaceValue;
        for (var each = 0; each <= index; each++)
        {
            var declaration = type.Types[each];
            name = (name.Length > 0 ? name + "." : "") + declaration.ValueName + declaration.TypeParameters;
        }

        return name;
    }

    // Whether the type parameters as written, "<TKey, @TValue>", have the name, as a value.
    private static bool HasTypeParameter(string typeParameters, string name) =>
        typeParameters.Length > 2
        && typeParameters
            .Substring(1, typeParameters.Length - 2)
            .Split(',')
            .Any(parameter => string.Equals(parameter.Trim().TrimStart('@'), name, StringComparison.Ordinal));
}
