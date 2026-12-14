namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// An error number that one engine of the family alone gives, with the text a failure of it holds in place of the
/// server's message, and the help that mends it.
/// </summary>
/// <param name="Number">The error's number.</param>
/// <param name="Text">
/// The text of the failure: one of the describer's own texts, or the server's message when the number names no
/// account, which would put it into a capture.
/// </param>
/// <param name="Help">What the user does to mend it, or null when the failure holds none.</param>
internal sealed record MySqlServerErrorRow(int Number, string Text, string? Help);
