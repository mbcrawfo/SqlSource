namespace SqlSource.Tool.Describing.MySql;

/// <summary>The name of each call the describer of MySQL's family asks through the exchange.</summary>
/// <remarks>
/// A value never changes: every capture records the name of each call it holds, and a recorded answer is found by it.
/// A call is added and never renamed, as <c>src/SqlSource.Tool/Describing/AGENTS.md</c> says.
/// </remarks>
internal static class MySqlFamilyCallNames
{
    public const string Open = "open";

    public const string Prepare = "prepare";
}
