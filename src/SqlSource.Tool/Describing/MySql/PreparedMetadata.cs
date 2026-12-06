using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Threading;
using MySqlConnector;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// Reads the column and parameter definitions a server answered to a prepare, which MySqlConnector keeps for the
/// session and gives through no public member, and empties the driver's map of prepared texts.  The one file of the
/// describer that uses reflection on the driver.
/// </summary>
/// <remarks>
/// <para>
/// The route is <c>MySqlConnection.Session</c>, an internal <c>ServerSession</c>; its
/// <c>TryGetPreparedStatement(commandText)</c>, the <c>PreparedStatements</c> of a text; their <c>Statements</c>, one
/// <c>PreparedStatement</c> for each statement the driver split the text into; and each one's <c>Columns</c> and
/// <c>Parameters</c>, arrays of <c>ColumnDefinitionPayload</c> or null for none.  The map is emptied by the private
/// <c>ServerSession.ClearPreparedStatements()</c>, which the pool's own reset calls and
/// <c>MySqlConnection.ResetConnectionAsync</c> does not (the findings of the epic,
/// <c>docs/superpowers/specs/2026-12-03-mysql-mariadb/verified-findings.md</c>, "Reflection").
/// </para>
/// <para>
/// <see cref="WrittenFor" /> is the version whose members were read, a constant and not the loaded assembly's, so that
/// moving the package fails <c>PreparedMetadataTests</c> until a person has read the members again.  A member that is
/// not found, a null session and no prepared statement after a prepare that did not throw are a bug, never "no
/// columns": each is an <see cref="InvalidOperationException" /> that says what is wrong, the route, the driver's
/// version and <see cref="WrittenFor" />, which the run reports as <c>SQLSRC200</c>.
/// </para>
/// </remarks>
internal static class PreparedMetadata
{
    /// <summary>The version of MySqlConnector whose members this class was written for.</summary>
    public const string WrittenFor = "3.0.0";

    [SuppressMessage(
        "Major Code Smell",
        "S3011:Reflection should not be used to increase accessibility of classes, methods, or fields",
        Justification = "MySqlConnector keeps a prepare's definitions in internal types and offers no public way to "
            + "them or to emptying its map of prepared texts; WrittenFor and PreparedMetadataTests hold the access."
    )]
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // Once for the process; a failure is kept and thrown again, as itself.
    private static readonly Lazy<Members> Found = new(Find, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// Finds every member this class reads, or throws an <see cref="InvalidOperationException" />.  The search runs
    /// once, so a call after the first only reads its result.
    /// </summary>
    /// <remarks>
    /// Only <c>PreparedMetadataTests</c> calls it: it pins the reflection against the pinned MySqlConnector with no
    /// server.  The tool finds the members on their first use instead.
    /// </remarks>
    public static void Resolve() => _ = Found.Value;

    /// <summary>
    /// The definitions the server answered to the prepare of <paramref name="commandText" /> on the connection, copied
    /// whole: the driver reads a definition's names lazily from a buffer it owns and frees at a reset.  Of a text the
    /// driver split into more than one statement, the count alone.
    /// </summary>
    /// <param name="connection">The open connection the text was prepared on.</param>
    /// <param name="commandText">
    /// The command's text exactly as it was prepared, by which the driver keys its map.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// A member is not found, the connection has no session, or the driver holds no prepared statement of the text.
    /// </exception>
    public static PreparedRead Read(MySqlConnection connection, string commandText)
    {
        var members = Found.Value;
        var session = SessionOf(connection, members);
        var prepared =
            members.TryGetPreparedStatement.Invoke(session, [commandText])
            ?? throw Problem("the driver holds no prepared statement of the text after a prepare that did not throw");
        var statements = new List<object>();
        foreach (var statement in (IEnumerable?)members.Statements.GetValue(prepared) ?? Array.Empty<object>())
        {
            statements.Add(statement);
        }

        if (statements.Count != 1)
        {
            return new PreparedRead(statements.Count, [], []);
        }

        return new PreparedRead(
            1,
            DefinitionsOf(members.Columns.GetValue(statements[0]), members),
            DefinitionsOf(members.Parameters.GetValue(statements[0]), members)
        );
    }

    /// <summary>
    /// Empties the driver's map of the session's prepared texts, which <c>ResetConnectionAsync</c> leaves: a text in it
    /// is prepared again by nothing sent, with the definitions of the first prepare, and executing it fails with
    /// <c>1243</c> once a reset has closed its statement on the server.
    /// </summary>
    /// <param name="connection">The open connection whose session was reset.</param>
    /// <exception cref="InvalidOperationException">A member is not found, or the connection has no session.</exception>
    public static void ClearPreparedStatements(MySqlConnection connection)
    {
        var members = Found.Value;
        _ = members.Clear.Invoke(SessionOf(connection, members), []);
    }

    /// <summary>
    /// The message of a failure to read the prepare's metadata: what is wrong, then where the describer reads it from,
    /// the version of MySqlConnector that is loaded and the one this class was written for.
    /// </summary>
    internal static string MessageOf(string what) =>
        $"{what}; the describer reads the prepare's metadata from MySqlConnection.Session, "
        + $"and MySqlConnector is {LoadedVersion}, the describer was written for {WrittenFor}";

    // The loaded driver's version, without the commit of its informational version.
    private static string LoadedVersion =>
        MySqlFamilyConnection.DriverVersion ?? typeof(MySqlConnection).Assembly.GetName().Version!.ToString(3);

    private static object SessionOf(MySqlConnection connection, Members members) =>
        members.Session.GetValue(connection) ?? throw Problem("MySqlConnection.Session is null");

    private static MySqlFamilyColumnDefinition[] DefinitionsOf(object? payloads, Members members)
    {
        if (payloads is not Array array)
        {
            return [];
        }

        var definitions = new MySqlFamilyColumnDefinition[array.Length];
        for (var index = 0; index < array.Length; index++)
        {
            var payload = array.GetValue(index) ?? throw Problem($"definition {index} of the prepare is null");
            definitions[index] = new MySqlFamilyColumnDefinition(
                TextOf(members.SchemaName, payload),
                TextOf(members.Table, payload),
                TextOf(members.PhysicalTable, payload),
                TextOf(members.Name, payload),
                TextOf(members.PhysicalName, payload),
                NumberOf(members.CharacterSet, payload),
                (uint)members.ColumnLength.GetValue(payload)!,
                NumberOf(members.ColumnType, payload),
                NumberOf(members.ColumnFlags, payload),
                (byte)members.Decimals.GetValue(payload)!
            );
        }

        return definitions;
    }

    private static string TextOf(PropertyInfo property, object payload) =>
        (string?)property.GetValue(payload) ?? string.Empty;

    // The value of one of the driver's enums, as the number the protocol sent.
    private static int NumberOf(PropertyInfo property, object payload) =>
        Convert.ToInt32(property.GetValue(payload), CultureInfo.InvariantCulture);

    private static Members Find()
    {
        var session = PropertyOf(typeof(MySqlConnection), "Session");
        var serverSession = session.PropertyType;
        var tryGet =
            serverSession.GetMethod("TryGetPreparedStatement", Instance, [typeof(string)])
            ?? throw Problem($"there is no method {serverSession.Name}.TryGetPreparedStatement(string)");
        var clear =
            serverSession.GetMethod("ClearPreparedStatements", Instance, Type.EmptyTypes)
            ?? throw Problem($"there is no method {serverSession.Name}.ClearPreparedStatements()");
        var statements = PropertyOf(tryGet.ReturnType, "Statements");
        if (
            !statements.PropertyType.IsGenericType
            || statements.PropertyType.GetGenericTypeDefinition() != typeof(IReadOnlyList<>)
        )
        {
            throw Problem($"{tryGet.ReturnType.Name}.Statements is not a list");
        }

        var statement = statements.PropertyType.GetGenericArguments()[0];
        var columns = PropertyOf(statement, "Columns");
        var parameters = PropertyOf(statement, "Parameters");
        var payload =
            columns.PropertyType.GetElementType() ?? throw Problem($"{statement.Name}.Columns is not an array");
        if (parameters.PropertyType != columns.PropertyType)
        {
            throw Problem($"{statement.Name}.Parameters is not an array of {payload.Name}");
        }

        return new Members(
            session,
            tryGet,
            clear,
            statements,
            columns,
            parameters,
            Typed(payload, "SchemaName", typeof(string)),
            Typed(payload, "Table", typeof(string)),
            Typed(payload, "PhysicalTable", typeof(string)),
            Typed(payload, "Name", typeof(string)),
            Typed(payload, "PhysicalName", typeof(string)),
            Enum(payload, "CharacterSet"),
            Typed(payload, "ColumnLength", typeof(uint)),
            Enum(payload, "ColumnType"),
            Enum(payload, "ColumnFlags"),
            Typed(payload, "Decimals", typeof(byte))
        );
    }

    private static PropertyInfo PropertyOf(Type type, string name) =>
        type.GetProperty(name, Instance) ?? throw Problem($"there is no property {type.Name}.{name}");

    private static PropertyInfo Typed(Type type, string name, Type expected)
    {
        var property = PropertyOf(type, name);
        return property.PropertyType == expected
            ? property
            : throw Problem($"{type.Name}.{name} is a {property.PropertyType.Name}, not a {expected.Name}");
    }

    private static PropertyInfo Enum(Type type, string name)
    {
        var property = PropertyOf(type, name);
        return property.PropertyType.IsEnum
            ? property
            : throw Problem($"{type.Name}.{name} is a {property.PropertyType.Name}, not an enum");
    }

    private static InvalidOperationException Problem(string what) => new(MessageOf(what));

    private sealed record Members(
        PropertyInfo Session,
        MethodInfo TryGetPreparedStatement,
        MethodInfo Clear,
        PropertyInfo Statements,
        PropertyInfo Columns,
        PropertyInfo Parameters,
        PropertyInfo SchemaName,
        PropertyInfo Table,
        PropertyInfo PhysicalTable,
        PropertyInfo Name,
        PropertyInfo PhysicalName,
        PropertyInfo CharacterSet,
        PropertyInfo ColumnLength,
        PropertyInfo ColumnType,
        PropertyInfo ColumnFlags,
        PropertyInfo Decimals
    );
}

/// <summary>
/// What <see cref="PreparedMetadata.Read" /> copied of a prepare: the number of statements the driver made of the
/// text, and the definitions of its one statement's columns and parameters, none when it made more than one.
/// </summary>
internal sealed record PreparedRead(
    int Statements,
    IReadOnlyList<MySqlFamilyColumnDefinition> Columns,
    IReadOnlyList<MySqlFamilyColumnDefinition> Parameters
);
