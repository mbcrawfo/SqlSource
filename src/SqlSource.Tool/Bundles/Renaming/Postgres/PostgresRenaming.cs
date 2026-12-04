using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Postgres;

namespace SqlSource.Tool.Bundles.Renaming.Postgres;

/// <summary>
/// PostgreSQL's part of the renaming, which <see cref="EngineRenamings.For" /> gives: its words by
/// <see cref="PostgresWords" />, its members' rules and its own rows by <see cref="PostgresFieldRules" />, its settings
/// and errors by <see cref="PostgresOwnStrings" />, its plans by <see cref="PostgresPlanRenamer" />, and what its
/// pipeline makes by <see cref="PostgresDerivations" />.
/// </summary>
/// <remarks>
/// This class only delegates, PostgreSQL's own strings by the field's method and path; a decision goes in the file of
/// its concern, never here.
/// </remarks>
internal sealed class PostgresRenaming : IEngineRenaming
{
    private PostgresRenaming() { }

    /// <summary>The one instance, which holds nothing of a bundle.</summary>
    public static PostgresRenaming Instance { get; } = new();

    /// <inheritdoc />
    public SqlDialect Dialect => SqlDialect.PostgreSql;

    /// <summary>
    /// An ASCII digit: a <c>$</c> before a digit is a parameter or a dollar quote, which the lexer reads apart.
    /// </summary>
    public bool IsNumberStart(string text, int at, int end) => char.IsAsciiDigit(text[at]);

    /// <inheritdoc />
    public bool IsWordStart(char character) => PostgresWords.IsWordStart(character);

    /// <inheritdoc />
    public bool IsWordPart(char character) => PostgresWords.IsWordPart(character);

    /// <inheritdoc />
    public string Fold(string spelling, bool quoted) => PostgresWords.Fold(spelling, quoted);

    /// <inheritdoc />
    public string Spelled(string spelling, bool quoted) => PostgresWords.Fold(spelling, quoted);

    /// <inheritdoc />
    public bool IsEngineWord(string spelling, bool quoted) => PostgresWords.IsEngineWord(spelling, quoted);

    /// <inheritdoc />
    public FieldRule? RuleOf(string method, string path) => PostgresFieldRules.RuleOf(method, path);

    /// <inheritdoc />
    public bool IsEngineRow(string method, string path, JsonObject row) => PostgresFieldRules.IsEngineRow(row);

    /// <summary>None: PostgreSQL's pipeline makes no copy of a parameter.</summary>
    public IEnumerable<ParameterCopy> CopiesIn(string method, JsonObject call) => [];

    /// <summary>The names of an <c>explain</c> call's plan; no other call has a name only the engine finds.</summary>
    public void Register(RenamingCall call, IRenamingScope scope)
    {
        if (call.Method == PostgresCallNames.Explain)
        {
            PostgresPlanRenamer.Register(call, scope);
        }
    }

    /// <summary>
    /// <c>open</c>'s setting, an error's message, <c>check</c>'s driver error or <c>explain</c>'s plan, by the
    /// field's method and path.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field is no member that has the rule.</exception>
    public string RenameOwn(RenamingField field, IRenamingScope scope)
    {
        var own = OwnOf(field.Method, field.Path);
        return own switch
        {
            Own.Setting => PostgresOwnStrings.Setting(field, scope),
            Own.Message => PostgresOwnStrings.Message(field, scope),
            Own.Plan => PostgresPlanRenamer.Rename(field, scope),
            _ => throw UnexpectedEnumValueException.Of(own),
        };
    }

    /// <summary>The words of a renamed member, by the same dispatch as <see cref="RenameOwn" />.</summary>
    /// <exception cref="InvalidOperationException">The field is no member that has the rule.</exception>
    public IEnumerable<string> WordsOf(RenamingField field)
    {
        var own = OwnOf(field.Method, field.Path);
        return own switch
        {
            Own.Setting => PostgresOwnStrings.WordsOfSetting(field),
            Own.Message => PostgresOwnStrings.WordsOfMessage(field),
            Own.Plan => PostgresPlanRenamer.WordsOf(field),
            _ => throw UnexpectedEnumValueException.Of(own),
        };
    }

    /// <inheritdoc />
    public void Derive(RenamingCall call, IReadOnlyList<RenamingCall> calls, IRenamingScope scope) =>
        PostgresDerivations.Derive(call, calls, scope);

    /// <inheritdoc />
    public void DeriveEntry(JsonObject entry, IReadOnlyList<RenamingCall> calls) =>
        PostgresDerivations.DeriveEntry(entry, calls);

    /// <summary>
    /// Which of PostgreSQL's own strings a member is.  The field table gives the rule to these members alone, so any
    /// other is a bug.
    /// </summary>
    /// <exception cref="InvalidOperationException">The member has no rule <see cref="FieldRuleKind.Own" />.</exception>
    internal static Own OwnOf(string method, string path) =>
        (method, path) switch
        {
            (PostgresCallNames.Open, PostgresFieldRules.SettingValue) => Own.Setting,
            (_, PostgresFieldRules.ErrorMessage) => Own.Message,
            (PostgresCallNames.Check, PostgresFieldRules.DriverErrorMessage) => Own.Message,
            (PostgresCallNames.Explain, PostgresFieldRules.Plan) => Own.Plan,
            _ => throw new InvalidOperationException(
                $"The member '{method} {path}' has no rule {nameof(FieldRuleKind.Own)} of PostgreSQL's."
            ),
        };

    /// <summary>Which of PostgreSQL's own strings a member is.</summary>
    internal enum Own
    {
        Setting,
        Message,
        Plan,
    }
}
