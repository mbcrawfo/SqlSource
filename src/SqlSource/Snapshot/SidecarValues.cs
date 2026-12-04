namespace SqlSource.Snapshot;

/// <summary>
/// The values that schemas/sidecar-v1.schema.json lists and describes, which the tool writes.  A reader keeps an
/// engine, a PostgreSQL kind or a provenance value it does not know, so those lists are open; a result kind it does not
/// know is an error of the sidecar.
/// </summary>
internal static class SidecarValues
{
    /// <summary>The engines whose type shape this version knows.  They are the dialects' canonical names.</summary>
    public static class Engine
    {
        public const string Postgres = "postgres";
        public const string SqlServer = "mssql";
        public const string MySql = "mysql";
        public const string MariaDb = "mariadb";
    }

    public static class ResultKind
    {
        public const string Rows = "rows";
        public const string None = "none";
    }

    public static class Plan
    {
        public const string NotNeeded = "not-needed";
        public const string Walked = "walked";
        public const string Unavailable = "unavailable";
        public const string Skipped = "skipped";
    }

    public static class TableMatch
    {
        public const string Matched = "matched";
        public const string NoOrigin = "no-origin";
        public const string SeveralTables = "several-tables";
        public const string NamesDiffer = "names-differ";
        public const string ColumnsDiffer = "columns-differ";
        public const string OrderDiffers = "order-differs";
        public const string NullabilityDiffers = "nullability-differs";
    }

    public static class TypeSource
    {
        public const string Inferred = "inferred";
        public const string InferredFromCopies = "inferred-from-copies";
        public const string Declared = "declared";
    }

    public static class NullableSource
    {
        public const string Server = "server";
        public const string Catalog = "catalog";
        public const string OuterJoin = "outer-join";
        public const string View = "view";
        public const string ForeignTable = "foreign-table";
        public const string Expression = "expression";
        public const string SetOperation = "set-operation";
        public const string NoOrigin = "no-origin";
        public const string Heuristic = "heuristic";
    }

    /// <summary>The kinds of a PostgreSQL type.</summary>
    public static class Kind
    {
        public const string Base = "base";
        public const string Array = "array";
        public const string Domain = "domain";
        public const string Enum = "enum";
        public const string Range = "range";
        public const string Multirange = "multirange";
        public const string Composite = "composite";
    }
}
