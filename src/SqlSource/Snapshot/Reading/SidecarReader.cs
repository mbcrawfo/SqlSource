using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Text;

namespace SqlSource.Snapshot.Reading;

/// <summary>
/// Reads a sidecar, by the reader rules of docs/architecture/sidecar-format.md.  It never throws, whatever the text: a
/// file a user can commit must not cost every type its generated code.
/// </summary>
/// <remarks>
/// Two passes.  The first checks that the text is one JSON object nested at most
/// <see cref="SidecarTokenizer.MaxDepth" /> levels.  The second reads <c>formatVersion</c> before anything else: a
/// reader of this format cannot say whether a file of another is well formed, so such a file is read as its version
/// alone.  Then it reads the model.  An unknown key is skipped with its value at every level, a key the format marks
/// "always" that is absent is read as null unless a reader cannot do without it, and the first error ends the read.
/// A file the tool wrote is tokenized twice and no more: keep it so.
/// </remarks>
internal static class SidecarReader
{
    private static readonly string[] VersionKeys = [SidecarKeys.FormatVersion];

    private static readonly string[] TopKeys =
    [
        SidecarKeys.FormatVersion,
        SidecarKeys.ToolVersion,
        SidecarKeys.Queries,
    ];

    private static readonly string[] EntryKeys =
    [
        SidecarKeys.Hash,
        SidecarKeys.DescriberRevision,
        SidecarKeys.ToolVersion,
        SidecarKeys.Engine,
        SidecarKeys.Database,
        SidecarKeys.ServerVersion,
        SidecarKeys.ResultKind,
        SidecarKeys.MatchesTable,
        SidecarKeys.Plan,
        SidecarKeys.TableMatch,
        SidecarKeys.Parameters,
        SidecarKeys.Columns,
    ];

    private static readonly string[] TableKeys = [SidecarKeys.Schema, SidecarKeys.Table];

    private static readonly string[] ParameterKeys =
    [
        SidecarKeys.Name,
        SidecarKeys.Ordinal,
        SidecarKeys.Type,
        SidecarKeys.Nullable,
        SidecarKeys.TypeSource,
    ];

    private static readonly string[] ColumnKeys =
    [
        SidecarKeys.Ordinal,
        SidecarKeys.Name,
        SidecarKeys.Type,
        SidecarKeys.Nullable,
        SidecarKeys.NullableSource,
        SidecarKeys.Origin,
        SidecarKeys.Identity,
        SidecarKeys.Computed,
    ];

    private static readonly string[] OriginKeys = [SidecarKeys.Schema, SidecarKeys.Table, SidecarKeys.Column];

    /// <summary>
    /// Reads <paramref name="text" />, the text of a <c>.sql.json</c> file without a byte order mark.
    /// <paramref name="unreleased" /> says that the engines behind the switch of unreleased engines are on, and so
    /// whether a MySQL or MariaDB entry's types are read as <see cref="MySqlType" /> or as a name alone.  It has no
    /// default: a caller that said nothing would read the family's entries as names alone.
    /// </summary>
    public static SidecarReadResult Read(string text, bool unreleased)
    {
        if (CheckGrammar(text) is { } invalid)
        {
            return SidecarReadResult.Malformed(invalid);
        }

        var cursor = new SidecarCursor(text);
        var version = ReadVersion(cursor);
        if (cursor.Error is { } versionError)
        {
            return SidecarReadResult.Malformed(versionError);
        }

        if (version != SidecarFormat.Version)
        {
            return SidecarReadResult.OfAnotherVersion(version);
        }

        cursor.Position = 0;
        return ReadSidecar(cursor, unreleased);
    }

    private static SidecarError? CheckGrammar(string text)
    {
        var tokens = new SidecarTokenizer(text);
        var first = tokens.Next();
        if (first.Kind != SidecarTokenKind.ObjectStart)
        {
            return Invalid(first.Span);
        }

        if (!tokens.TrySkipValue(first, 0, out var problem))
        {
            return Invalid(problem);
        }

        var after = tokens.Next();
        return after.Kind == SidecarTokenKind.End ? null : Invalid(after.Span);
    }

    private static SidecarError Invalid(TextSpan span) => new(SidecarErrorKind.InvalidJson, span, null);

    // Reads to the first formatVersion.  When it is this reader's, the read stops there: the tool writes the key
    // third, so nothing of the queries has been passed over, and ReadSidecar starts again from the first brace and
    // finds a second formatVersion itself.  When it is another's, the read goes on to the end of the object, since
    // a second formatVersion is a mistake in any version and nothing else of such a file is judged.
    private static int ReadVersion(SidecarCursor cursor)
    {
        var brace = cursor.Next().Span;
        var seen = 0;
        var version = 0;
        while (cursor.NextKey(VersionKeys, ref seen) is not null)
        {
            version = cursor.ReadInt32(SidecarKeys.FormatVersion, orNull: false) ?? 0;
            if (version == SidecarFormat.Version)
            {
                return version;
            }
        }

        cursor.Require(VersionKeys, seen, brace, SidecarKeys.FormatVersion);
        return version;
    }

    private static SidecarReadResult ReadSidecar(SidecarCursor cursor, bool unreleased)
    {
        var brace = cursor.Next().Span;
        var seen = 0;
        string? toolVersion = null;
        var queries = EquatableArray<SidecarEntry>.Empty;
        for (var key = cursor.NextKey(TopKeys, ref seen); key is not null; key = cursor.NextKey(TopKeys, ref seen))
        {
            switch (key)
            {
                case SidecarKeys.FormatVersion:
                    // ReadVersion read it.  It is a key here so that a second one is a duplicate.
                    _ = cursor.Skip(cursor.Next());
                    break;
                case SidecarKeys.ToolVersion:
                    toolVersion = cursor.ReadString(key, orNull: false);
                    break;
                case SidecarKeys.Queries:
                    queries = ReadQueries(cursor, unreleased);
                    break;
                default:
                    cursor.SkipValue();
                    break;
            }
        }

        cursor.Require(TopKeys, seen, brace, SidecarKeys.ToolVersion);
        cursor.Require(TopKeys, seen, brace, SidecarKeys.Queries);
        return cursor.Error is { } error
            ? SidecarReadResult.Malformed(error)
            : SidecarReadResult.Of(new Sidecar(SidecarFormat.Version, toolVersion ?? string.Empty, queries));
    }

    private static EquatableArray<SidecarEntry> ReadQueries(SidecarCursor cursor, bool unreleased)
    {
        if (!cursor.BeginObject(SidecarKeys.Queries, orNull: false, out _))
        {
            return EquatableArray<SidecarEntry>.Empty;
        }

        var entries = ImmutableArray.CreateBuilder<SidecarEntry>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (cursor.NextMember(out var key))
        {
            var name = cursor.GetString(key);
            if (!names.Add(name))
            {
                cursor.Fail(SidecarErrorKind.DuplicateKey, key.Span, name);
            }
            else if (ReadEntry(cursor, name, key.Span, unreleased) is { } entry)
            {
                entries.Add(entry);
            }
        }

        return new EquatableArray<SidecarEntry>(entries.ToImmutable());
    }

    // The types of an entry's parameters and columns have the shape its engine picks.  The tool writes the engine
    // before them, and then they are read where they stand.  Key order is not significant to a reader, though: an
    // array that comes before the engine is passed over, and read once the object has ended.
    private static SidecarEntry? ReadEntry(SidecarCursor cursor, string name, TextSpan nameSpan, bool unreleased)
    {
        if (!cursor.BeginObject(name, orNull: false, out var brace))
        {
            return null;
        }

        var members = new EntryMembers
        {
            Unreleased = unreleased,
            Parameters = EquatableArray<SidecarParameter>.Empty,
            ParametersAt = -1,
            ColumnsAt = -1,
        };
        ReadMembers(cursor, ref members);
        CheckMembers(cursor, ref members, brace);
        if (
            cursor.Error is not null
            || members.Hash is not { } hash
            || members.ToolVersion is not { } toolVersion
            || members.Engine is not { } engine
            || members.ResultKind is not { } kind
        )
        {
            return null;
        }

        ReadDeferred(cursor, engine, ref members);
        if (cursor.Error is not null)
        {
            return null;
        }

        return new SidecarEntry(
            name,
            nameSpan,
            hash,
            members.DescriberRevision ?? DescriberRevisions.OfUnrevised(toolVersion),
            toolVersion,
            engine,
            members.Database,
            members.ServerVersion,
            kind,
            members.MatchesTable,
            members.Plan,
            members.TableMatch,
            members.Parameters,
            members.Columns
        );
    }

    // Reads every member of the entry, to its closing brace.
    private static void ReadMembers(SidecarCursor cursor, ref EntryMembers members)
    {
        var seen = 0;
        for (var key = cursor.NextKey(EntryKeys, ref seen); key is not null; key = cursor.NextKey(EntryKeys, ref seen))
        {
            switch (key)
            {
                case SidecarKeys.Hash:
                    members.Hash = cursor.ReadString(key, orNull: false);
                    break;
                case SidecarKeys.DescriberRevision:
                    members.DescriberRevision = cursor.ReadInt32(key, orNull: false);
                    break;
                case SidecarKeys.ToolVersion:
                    members.ToolVersion = cursor.ReadString(key, orNull: false);
                    break;
                case SidecarKeys.Engine:
                    members.Engine = cursor.ReadString(key, orNull: false);
                    break;
                case SidecarKeys.Database:
                    members.Database = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.ServerVersion:
                    members.ServerVersion = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.ResultKind:
                    members.ResultKind = ReadResultKind(cursor);
                    break;
                case SidecarKeys.MatchesTable:
                    members.MatchesTable = ReadTable(cursor);
                    break;
                case SidecarKeys.Plan:
                    members.Plan = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.TableMatch:
                    members.TableMatch = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.Parameters:
                    ReadParametersOrDefer(cursor, ref members);
                    break;
                case SidecarKeys.Columns:
                    members.ColumnsKey = cursor.KeySpan;
                    ReadColumnsOrDefer(cursor, ref members);
                    break;
                default:
                    cursor.SkipValue();
                    break;
            }
        }

        members.Seen = seen;
    }

    // Reads the parameters where they stand when the entry's engine is known.  Otherwise passes over them and keeps
    // the offset to read them from, which is -1 when there is nothing left to read.
    private static void ReadParametersOrDefer(SidecarCursor cursor, ref EntryMembers members)
    {
        if (members.Engine is { } engine)
        {
            members.Parameters = ReadParameters(cursor, engine, members.Unreleased);
        }
        else
        {
            members.ParametersAt = cursor.DeferArray(SidecarKeys.Parameters);
        }
    }

    private static void ReadColumnsOrDefer(SidecarCursor cursor, ref EntryMembers members)
    {
        if (members.Engine is { } engine)
        {
            members.Columns = ReadColumns(cursor, engine, members.Unreleased);
        }
        else
        {
            members.ColumnsAt = cursor.DeferArray(SidecarKeys.Columns);
        }
    }

    // What an entry must hold, and what it must not: columns beside a result that has no rows.  The first mistake
    // found is the entry's error, so the order of the checks is what a user reads.
    private static void CheckMembers(SidecarCursor cursor, ref EntryMembers members, TextSpan brace)
    {
        var seen = members.Seen;
        cursor.Require(EntryKeys, seen, brace, SidecarKeys.Hash);
        cursor.Require(EntryKeys, seen, brace, SidecarKeys.ToolVersion);
        cursor.Require(EntryKeys, seen, brace, SidecarKeys.Engine);
        cursor.Require(EntryKeys, seen, brace, SidecarKeys.ResultKind);
        cursor.Require(EntryKeys, seen, brace, SidecarKeys.Parameters);
        if (members.ResultKind == SidecarResultKind.Rows)
        {
            cursor.Require(EntryKeys, seen, brace, SidecarKeys.Columns);
        }

        if (members.ResultKind == SidecarResultKind.None && SidecarCursor.Has(EntryKeys, seen, SidecarKeys.Columns))
        {
            cursor.Fail(SidecarErrorKind.ColumnsWithoutRows, members.ColumnsKey);
        }
    }

    // Reads the arrays that were passed over, and comes back to the end of the entry.
    private static void ReadDeferred(SidecarCursor cursor, string engine, ref EntryMembers members)
    {
        var end = cursor.Position;
        if (members.ParametersAt >= 0)
        {
            cursor.Position = members.ParametersAt;
            members.Parameters = ReadParameters(cursor, engine, members.Unreleased);
        }

        if (members.ColumnsAt >= 0)
        {
            cursor.Position = members.ColumnsAt;
            members.Columns = ReadColumns(cursor, engine, members.Unreleased);
        }

        cursor.Position = end;
    }

    // What was read of an entry's members.  A value, handed on by reference: an entry costs no object but itself.
    private record struct EntryMembers
    {
        /// <summary>The keys that were found, by the bits <see cref="SidecarCursor.NextKey" /> keeps.</summary>
        public int Seen { get; set; }

        /// <summary>
        /// Whether the unreleased engines are on, which the types of the family's entries are read by.
        /// </summary>
        public bool Unreleased { get; set; }

        public string? Hash { get; set; }

        public int? DescriberRevision { get; set; }

        public string? ToolVersion { get; set; }

        public string? Engine { get; set; }

        public string? Database { get; set; }

        public string? ServerVersion { get; set; }

        public SidecarResultKind? ResultKind { get; set; }

        public SidecarTable? MatchesTable { get; set; }

        public string? Plan { get; set; }

        public string? TableMatch { get; set; }

        public EquatableArray<SidecarParameter> Parameters { get; set; }

        public EquatableArray<SidecarColumn>? Columns { get; set; }

        /// <summary>Where the parameters that were passed over start, or -1.</summary>
        public int ParametersAt { get; set; }

        /// <summary>Where the columns that were passed over start, or -1.</summary>
        public int ColumnsAt { get; set; }

        /// <summary>The span of the key of the columns, for the error of columns without rows.</summary>
        public TextSpan ColumnsKey { get; set; }
    }

    private static SidecarResultKind? ReadResultKind(SidecarCursor cursor)
    {
        var token = cursor.Next();
        if (token.Kind != SidecarTokenKind.String)
        {
            cursor.WrongType(token, SidecarKeys.ResultKind);
            return null;
        }

        if (SidecarTokenizer.StringEquals(cursor.Text, token, SidecarValues.ResultKind.Rows))
        {
            return SidecarResultKind.Rows;
        }

        if (SidecarTokenizer.StringEquals(cursor.Text, token, SidecarValues.ResultKind.None))
        {
            return SidecarResultKind.None;
        }

        cursor.Fail(SidecarErrorKind.UnknownResultKind, token.Span, cursor.GetString(token));
        return null;
    }

    private static SidecarTable? ReadTable(SidecarCursor cursor)
    {
        if (!cursor.BeginObject(SidecarKeys.MatchesTable, orNull: true, out _))
        {
            return null;
        }

        var seen = 0;
        string? schema = null;
        string? table = null;
        for (var key = cursor.NextKey(TableKeys, ref seen); key is not null; key = cursor.NextKey(TableKeys, ref seen))
        {
            switch (key)
            {
                case SidecarKeys.Schema:
                    schema = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.Table:
                    table = cursor.ReadString(key, orNull: true);
                    break;
                default:
                    cursor.SkipValue();
                    break;
            }
        }

        return new SidecarTable(schema, table);
    }

    private static EquatableArray<SidecarParameter> ReadParameters(SidecarCursor cursor, string engine, bool unreleased)
    {
        if (!cursor.BeginArray(SidecarKeys.Parameters, orNull: false))
        {
            return EquatableArray<SidecarParameter>.Empty;
        }

        var parameters = ImmutableArray.CreateBuilder<SidecarParameter>();
        while (cursor.NextElement(out var first))
        {
            if (ReadParameter(cursor, first, engine, unreleased, parameters.Count) is { } parameter)
            {
                parameters.Add(parameter);
            }
        }

        return new EquatableArray<SidecarParameter>(parameters.ToImmutable());
    }

    private static SidecarParameter? ReadParameter(
        SidecarCursor cursor,
        SidecarToken first,
        string engine,
        bool unreleased,
        int index
    )
    {
        if (first.Kind != SidecarTokenKind.ObjectStart)
        {
            cursor.WrongType(first, SidecarKeys.Parameters);
            return null;
        }

        var seen = 0;
        string? name = null;
        SidecarType? type = null;
        bool? nullable = null;
        string? typeSource = null;
        for (
            var key = cursor.NextKey(ParameterKeys, ref seen);
            key is not null;
            key = cursor.NextKey(ParameterKeys, ref seen)
        )
        {
            switch (key)
            {
                case SidecarKeys.Name:
                    name = cursor.ReadString(key, orNull: false);
                    break;
                case SidecarKeys.Ordinal:
                    ReadOrdinal(cursor, index);
                    break;
                case SidecarKeys.Type:
                    type = SidecarTypeReader.Read(cursor, engine, orNull: true, isParameter: true, unreleased);
                    break;
                case SidecarKeys.Nullable:
                    nullable = cursor.ReadBoolean(key);
                    break;
                case SidecarKeys.TypeSource:
                    typeSource = cursor.ReadString(key, orNull: true);
                    break;
                default:
                    cursor.SkipValue();
                    break;
            }
        }

        cursor.Require(ParameterKeys, seen, first.Span, SidecarKeys.Name);
        cursor.Require(ParameterKeys, seen, first.Span, SidecarKeys.Ordinal);
        cursor.Require(ParameterKeys, seen, first.Span, SidecarKeys.Nullable);
        return cursor.Error is null && name is not null
            ? new SidecarParameter(name, index, type, nullable, typeSource)
            : null;
    }

    private static EquatableArray<SidecarColumn> ReadColumns(SidecarCursor cursor, string engine, bool unreleased)
    {
        if (!cursor.BeginArray(SidecarKeys.Columns, orNull: false))
        {
            return EquatableArray<SidecarColumn>.Empty;
        }

        var columns = ImmutableArray.CreateBuilder<SidecarColumn>();
        while (cursor.NextElement(out var first))
        {
            if (ReadColumn(cursor, first, engine, unreleased, columns.Count) is { } column)
            {
                columns.Add(column);
            }
        }

        return new EquatableArray<SidecarColumn>(columns.ToImmutable());
    }

    private static SidecarColumn? ReadColumn(
        SidecarCursor cursor,
        SidecarToken first,
        string engine,
        bool unreleased,
        int index
    )
    {
        if (first.Kind != SidecarTokenKind.ObjectStart)
        {
            cursor.WrongType(first, SidecarKeys.Columns);
            return null;
        }

        var seen = 0;
        string? name = null;
        SidecarType? type = null;
        bool? nullable = null;
        string? nullableSource = null;
        SidecarOrigin? origin = null;
        bool? identity = null;
        bool? computed = null;
        for (
            var key = cursor.NextKey(ColumnKeys, ref seen);
            key is not null;
            key = cursor.NextKey(ColumnKeys, ref seen)
        )
        {
            switch (key)
            {
                case SidecarKeys.Ordinal:
                    ReadOrdinal(cursor, index);
                    break;
                case SidecarKeys.Name:
                    name = cursor.ReadString(key, orNull: false);
                    break;
                case SidecarKeys.Type:
                    type = SidecarTypeReader.Read(cursor, engine, orNull: false, isParameter: false, unreleased);
                    break;
                case SidecarKeys.Nullable:
                    nullable = cursor.ReadBoolean(key);
                    break;
                case SidecarKeys.NullableSource:
                    nullableSource = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.Origin:
                    origin = ReadOrigin(cursor);
                    break;
                case SidecarKeys.Identity:
                    identity = cursor.ReadBoolean(key);
                    break;
                case SidecarKeys.Computed:
                    computed = cursor.ReadBoolean(key);
                    break;
                default:
                    cursor.SkipValue();
                    break;
            }
        }

        cursor.Require(ColumnKeys, seen, first.Span, SidecarKeys.Ordinal);
        cursor.Require(ColumnKeys, seen, first.Span, SidecarKeys.Name);
        cursor.Require(ColumnKeys, seen, first.Span, SidecarKeys.Type);
        cursor.Require(ColumnKeys, seen, first.Span, SidecarKeys.Nullable);
        return cursor.Error is null && name is not null && type is not null
            ? new SidecarColumn(index, name, type, nullable, nullableSource, origin, identity, computed)
            : null;
    }

    // An ordinal is kept in the file so that a reordered list and a hand edit show.  It must be its index, so the
    // model takes the index.
    private static void ReadOrdinal(SidecarCursor cursor, int index)
    {
        var token = cursor.Next();
        if (!SidecarTokenizer.TryGetInt32(cursor.Text, token, out var ordinal))
        {
            cursor.WrongType(token, SidecarKeys.Ordinal);
        }
        else if (ordinal != index)
        {
            cursor.Fail(
                SidecarErrorKind.OrdinalMismatch,
                token.Span,
                cursor.Text.Substring(token.Span.Start, token.Span.Length)
            );
        }
    }

    private static SidecarOrigin? ReadOrigin(SidecarCursor cursor)
    {
        if (!cursor.BeginObject(SidecarKeys.Origin, orNull: true, out _))
        {
            return null;
        }

        var seen = 0;
        string? schema = null;
        string? table = null;
        string? column = null;
        for (
            var key = cursor.NextKey(OriginKeys, ref seen);
            key is not null;
            key = cursor.NextKey(OriginKeys, ref seen)
        )
        {
            switch (key)
            {
                case SidecarKeys.Schema:
                    schema = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.Table:
                    table = cursor.ReadString(key, orNull: true);
                    break;
                case SidecarKeys.Column:
                    column = cursor.ReadString(key, orNull: true);
                    break;
                default:
                    cursor.SkipValue();
                    break;
            }
        }

        return new SidecarOrigin(schema, table, column);
    }
}
