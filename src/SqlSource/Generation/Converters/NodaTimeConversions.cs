using SqlSource.Settings;
using SqlSource.Settings.Libraries;

namespace SqlSource.Generation.Converters;

/// <summary>
/// NodaTime's conversions on SQL Server: the edges that join NodaTime's types to the types a SQL Server driver reads
/// and writes, and the text of the class the generator emits to hold their methods.  One table drives both, so a
/// converter never names a method the class lacks.  It names NodaTime's types only as text.
/// </summary>
internal static class NodaTimeConversions
{
    /// <summary>The class's name, as a converter's method is written.</summary>
    public const string ClassName = "global::SqlSource.NodaTimeConversions";

    private const string ShortClassName = "NodaTimeConversions";

    // Each edge is written as C# writes the types of a converter, ClrTypeName.KeywordTextOf, which keeps the name of a
    // type with no keyword.  DateTime, DateTimeOffset and TimeSpan have none.
    private const string DateTime = "global::System.DateTime";

    private const string DateTimeOffset = "global::System.DateTimeOffset";

    private const string TimeSpan = "global::System.TimeSpan";

    private const string NodaTime = "global::NodaTime.";

    private static readonly LibraryScope Scope = LibraryScope.Of(SqlLibrary.NodaTime, Targets);

    // Every edge, in the order the class declares its methods.
    private static readonly ConversionEdge[] Table =
    [
        Edge(DateTime, NodaTime + "LocalDate", NodaTime + "LocalDate.FromDateTime(value)"),
        Edge(NodaTime + "LocalDate", DateTime, "value.ToDateTimeUnspecified()"),
        Edge(TimeSpan, NodaTime + "LocalTime", NodaTime + "LocalTime.FromTicksSinceMidnight(value.Ticks)"),
        Edge(NodaTime + "LocalTime", TimeSpan, "new global::System.TimeSpan(value.TickOfDay)"),
        Edge(DateTime, NodaTime + "LocalDateTime", NodaTime + "LocalDateTime.FromDateTime(value)"),
        Edge(NodaTime + "LocalDateTime", DateTime, "value.ToDateTimeUnspecified()"),
        Edge(DateTimeOffset, NodaTime + "OffsetDateTime", NodaTime + "OffsetDateTime.FromDateTimeOffset(value)"),
        Edge(NodaTime + "OffsetDateTime", DateTimeOffset, "value.ToDateTimeOffset()"),
        Edge(
            DateTime,
            NodaTime + "Instant",
            NodaTime
                + "Instant.FromDateTimeUtc(global::System.DateTime.SpecifyKind(value, global::System.DateTimeKind.Utc))"
        ),
        Edge(NodaTime + "Instant", DateTime, "value.ToDateTimeUtc()"),
        Edge(DateTimeOffset, NodaTime + "Instant", NodaTime + "Instant.FromDateTimeOffset(value)"),
        Edge(NodaTime + "Instant", DateTimeOffset, "value.ToDateTimeOffset()"),
        Edge(TimeSpan, NodaTime + "Duration", NodaTime + "Duration.FromTimeSpan(value)"),
        Edge(NodaTime + "Duration", TimeSpan, "value.ToTimeSpan()"),
    ];

    /// <summary>The fourteen edges, in the order of <see cref="ConverterSet.Comparer" />.</summary>
    public static EquatableArray<Converter> Edges { get; } =
        ConversionClass.EdgesOf(ClassName, ShortClassName, Table, static _ => true);

    /// <summary>
    /// The whole file of the class: the header every generated file has, then <c>internal static class
    /// NodaTimeConversions</c>, marked embedded, in the namespace <c>SqlSource</c> with one method for each edge.  It
    /// has <c>\n</c> line endings and compiles without a warning against NodaTime 3.1.9 and later.
    /// </summary>
    public static string Source { get; } = ConversionClass.SourceOf(ShortClassName, Table);

    // On PostgreSQL the plugin teaches Npgsql NodaTime's types, so only SQL Server is served.  IDE0072 holds the switch
    // whole.
    private static ConverterTargets Targets(DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => ConverterTargets.None,
            DatabaseEngine.SqlServer => ConverterTargetsExtensions.AllOf(engine),
            // Unit 3-6 decides what MySqlConnector reads of the library.
            DatabaseEngine.MySql or DatabaseEngine.MariaDb => ConverterTargets.None,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    // An edge of the table, whose body is an expression over the argument, value.
    private static ConversionEdge Edge(string argument, string returnType, string expression) =>
        new(argument, returnType, "=> " + expression + ";", Scope);
}
