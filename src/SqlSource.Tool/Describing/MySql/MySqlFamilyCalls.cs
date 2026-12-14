using System.Collections.Generic;

namespace SqlSource.Tool.Describing.MySql;

// What the describer of MySQL's family passes through the exchange, in one file: plain records that a capture can
// hold.  A method's name and a member's name are a contract with the captures that exist: a member is added, nullable,
// and none is renamed.  tests/SqlSource.Tool.Tests/Describing/Capture/CallRecordTests.cs holds each to the rule.

/// <summary>
/// The request of <c>open</c>.  It holds nothing: nothing of a connection may reach a capture.  Its one member is
/// static, so it is written as <c>{}</c>.
/// </summary>
internal sealed record MySqlFamilyOpenRequest
{
    public static MySqlFamilyOpenRequest Instance { get; } = new();
}

/// <summary>What a session knows of its server, or why none was opened.</summary>
/// <param name="Version">
/// <c>VERSION()</c> as the server gives it: <c>8.4.13</c>, <c>10.11.20-MariaDB-ubu2204</c>.  Not the handshake's
/// version, which starts with <c>5.5.5-</c> on MariaDB before 11.0.
/// </param>
/// <param name="DriverVersion">The version of the MySqlConnector that asked.</param>
/// <param name="Settings">
/// The session's <c>sql_mode</c>, the global <c>sql_mode</c> as <c>GLOBAL.sql_mode</c>, then
/// <c>collation_connection</c>.  The global mode is read for the refusal of <c>NoBackslashEscapes</c>.
/// </param>
/// <param name="Database"><c>DATABASE()</c>, or null when the session has none.</param>
/// <param name="NoBackslashEscapes">
/// The connection string's option of that name, false by default.  It is no secret, and is recorded so that a replay
/// refuses what the run refused.
/// </param>
/// <param name="Error">Why no session was opened, or null.</param>
internal sealed record MySqlFamilyOpenAnswer(
    string? Version,
    string? DriverVersion,
    IReadOnlyList<MySqlFamilySetting>? Settings,
    string? Database,
    bool? NoBackslashEscapes,
    MySqlFamilyServerError? Error
);

/// <summary>A setting of the session or the server that changes a description, by its name and its value.</summary>
internal sealed record MySqlFamilySetting(string Name, string Value);

/// <summary>
/// What the server or MySqlConnector said of a call it refused: one error, as a <c>MySqlException</c> holds one.  An
/// error of <c>open</c> keeps the number and the SQLSTATE and has a fixed text of the describer's own in place of the
/// message (<see cref="ConnectionErrors" />); one of a later call does so for the numbers
/// <see cref="ConnectionErrors.TextOf" /> and the flavour's <see cref="MySqlFlavour.ServerErrors" /> give a fixed text,
/// and on a lost connection, and keeps the server's message otherwise.
/// </summary>
/// <param name="Number">The error's number, <c>1045</c>; 0 for an error of the describer's own.</param>
/// <param name="SqlState">Its SQLSTATE, <c>28000</c>, or null where it has none, as the driver's <c>1042</c>.</param>
/// <param name="Message">The message, or the describer's fixed text.</param>
internal sealed record MySqlFamilyServerError(int Number, string? SqlState, string Message);

/// <summary>The request of <c>prepare</c>: a text to prepare on the server, and the names of its parameters.</summary>
/// <param name="Sql">The text, as it is sent.</param>
/// <param name="Parameters">
/// The names of the parameters without their prefix, in the list's order.  They decide what the driver sends: one
/// parameter of no value is added to the command for each.
/// </param>
internal sealed record MySqlFamilyPrepareRequest(string Sql, IReadOnlyList<string> Parameters);

/// <summary>
/// What the server answered to a prepare: the statements the driver made of the text, and the definitions of the one
/// statement's columns and parameters; or why it refused.  A statement's id is the server's and is not recorded.
/// </summary>
/// <param name="Statements">The number of statements the driver split the text into.</param>
/// <param name="Columns">
/// The definition of each column of the one statement, in order; none for a statement without rows, or when the driver
/// made more than one statement.
/// </param>
/// <param name="Parameters">The definition of each parameter of the one statement, in order.</param>
/// <param name="Error">Why the server or MySqlConnector refused the prepare, or null.</param>
internal sealed record MySqlFamilyPrepareAnswer(
    int? Statements,
    IReadOnlyList<MySqlFamilyColumnDefinition>? Columns,
    IReadOnlyList<MySqlFamilyColumnDefinition>? Parameters,
    MySqlFamilyServerError? Error
);

/// <summary>
/// One column definition packet of the protocol, as a prepare answers it for a column or a parameter, with every field
/// the describer reads, named for the protocol's fields.
/// </summary>
/// <param name="Schema">The database of the column's table; empty where the server gave none.</param>
/// <param name="Table">The table as the query names it, an alias included.</param>
/// <param name="OrgTable">The table's own name, or on MariaDB a derived table's alias.</param>
/// <param name="Name">The column as the query names it.</param>
/// <param name="OrgName">The column's own name.</param>
/// <param name="CharacterSet">The number of the column's collation, <c>63</c> for binary.</param>
/// <param name="ColumnLength">The column's length in bytes, as the server reports it.</param>
/// <param name="Type">The protocol's type: <c>3</c> for <c>LONG</c>, <c>253</c> for <c>VAR_STRING</c>.</param>
/// <param name="Flags">The protocol's flags: <c>1</c> not null, <c>32</c> unsigned, <c>128</c> binary.</param>
/// <param name="Decimals">The digits after the point, or of a time's fraction.</param>
internal sealed record MySqlFamilyColumnDefinition(
    string Schema,
    string Table,
    string OrgTable,
    string Name,
    string OrgName,
    int CharacterSet,
    long ColumnLength,
    int Type,
    int Flags,
    int Decimals
);
