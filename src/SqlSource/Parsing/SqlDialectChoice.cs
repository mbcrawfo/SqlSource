namespace SqlSource.Parsing;

/// <summary>
/// What a dialect setting names: a dialect, the options of that dialect that are on, and the version of its server,
/// zero when none is given, as a versioned comment writes it: <c>80036</c> for 8.0.36.
/// </summary>
/// <remarks>
/// The default value is <see cref="SqlDialect.Ansi" /> with no options.  Compared by value, so it can travel between
/// the steps of the generator's pipeline.
/// </remarks>
internal readonly record struct SqlDialectChoice(SqlDialect Dialect, SqlDialectOptions Options, int ServerVersion = 0)
{
    /// <summary>
    /// The message of an overload that takes a bare <see cref="SqlDialect" /> where a file's choice is wanted.  Each
    /// method that hashes, sends or writes a file's choice has one, marked obsolete as an error, so that the implicit
    /// conversion below cannot drop a file's options with nothing failing: a bare argument picks the overload and does
    /// not compile.
    /// </summary>
    public const string BareDialectRefused =
        "Pass the file's SqlDialectChoice: a bare SqlDialect would drop the file's options.";

    /// <summary>A dialect with no options.</summary>
    public static implicit operator SqlDialectChoice(SqlDialect dialect) => new(dialect, SqlDialectOptions.None);
}
