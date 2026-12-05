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
/// message (<see cref="ConnectionErrors" />).
/// </summary>
/// <param name="Number">The error's number, <c>1045</c>; 0 for an error of the describer's own.</param>
/// <param name="SqlState">Its SQLSTATE, <c>28000</c>, or null where it has none, as the driver's <c>1042</c>.</param>
/// <param name="Message">The message, or the describer's fixed text.</param>
internal sealed record MySqlFamilyServerError(int Number, string? SqlState, string Message);
