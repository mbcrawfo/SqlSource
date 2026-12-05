using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using SqlSource.Diagnostics;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Generation.Types.MappedTypes;
using SqlSource.Generation.Types.Maps;
using SqlSource.Parsing;
using SqlSource.Settings;
using SqlSource.Settings.ClrTypes;
using SqlSource.Settings.ColumnTypes;
using SqlSource.Settings.Libraries;
using SqlSource.Settings.TypeOverrides;
using SqlSource.Snapshot;

namespace SqlSource.Generation.Types;

/// <summary>
/// Gives each parameter and column of a file's usable entries its C# type: for a parameter, the one its
/// <c>-- param:</c> marker gives after <c>-&gt;</c>; for a column, the one its query's <c>-- column:</c> marker gives
/// after <c>-&gt;</c>, else the column types' for its source, from the most specific level that names it; else the
/// type override's, from the most specific level that names its key; else the row of a library that is on for the
/// query; or else the base map of its engine's, under the column of the project's driver of that engine.
/// </summary>
/// <remarks>
/// A query's parameters are typed before its columns, each in order, and its first failure is its one error, at its
/// name: the query then has no types.  A chosen type whose short name found a type that only a package brings is the
/// warning <c>SQLSRC284</c> at its name, for each column and parameter, and the type is kept.  A type of PostgreSQL
/// goes to <see cref="PostgresTypeMap" />, one of SQL Server to <see cref="SqlServerTypeMap" />, and one of MySQL or
/// MariaDB to <see cref="MySqlTypeMap" />, under the file's engine.  The map of a query's type override is the entries
/// of its file's engine, and its column types those of every level, each merged once for each distinct level of
/// markers, since the queries without markers of their own share their file header's.  An empty map, as in a project
/// without the override, is not asked at all.  A column's marker of <c>-&gt; default</c>
/// skips the column types alone.  The libraries that are on are resolved once for each distinct level of markers too:
/// a library is on when its winning entry says <c>on</c>, or when no entry or <c>default</c> wins and the probe's
/// default for the engine is on.  One whose assemblies the project lacks gives no rows, and its entry is recorded on
/// each query of the level.
/// </remarks>
internal static class QueryTyper
{
    // The place of a parameter's C# type that its -- param: marker gives, as SQLSRC250 to SQLSRC252 name it.
    private const string ParamMarker = "the -- param: marker of the parameter";

    // The place of a column's C# type that a -- column: marker of its query gives, by its name or by its source.
    private const string QueryColumnMarker = "a -- column: marker of the query";

    // Every library, in the order of its enum, which each level of markers asks the switch about.
    private static readonly SqlLibrary[] AllLibraries = (SqlLibrary[])Enum.GetValues(typeof(SqlLibrary));

    /// <summary>The types of the file's queries whose entries are usable, and the errors of the others.</summary>
    public static FileTypes Type(FileTypesInput input)
    {
        var check = input.Check;
        // A file no engine describes has no usable entry, so its input holds no file.
        if (input.File is not { Engine: { } engine } file)
        {
            return new FileTypes(
                check.NormalizedPath,
                EquatableArray<QueryTypes>.Empty,
                EquatableArray<DiagnosticInfo>.Empty
            );
        }

        var queries = ImmutableArray.CreateBuilder<QueryTypes>(check.UsableEntries.Count);
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
        var prefix = SqlDialectRules.For(file.DialectChoice).ParameterPrefix;
        var levels = new List<(SettingsLevel Markers, LevelTypes Types)>();
        var next = 0;
        foreach (var entry in check.UsableEntries)
        {
            // The entries are in the order of their queries in the file, so each search starts after the last.
            var at = QueryNames.IndexOf(file.Queries, entry.Name, next);
            if (at < 0)
            {
                continue;
            }

            next = at + 1;
            var query = file.Queries[at];
            var level = LevelTypesOf(query.Markers, input, engine, levels);
            var typing = new Typing(
                input.Drivers,
                engine,
                level.Lookup,
                level.ColumnTypes,
                level.Libraries,
                input.MappedTypes,
                query.NameLocation,
                diagnostics
            );
            if (TypeQuery(entry, query, prefix, typing) is { } types)
            {
                queries.Add(
                    level.UnavailableLibraries.Count == 0
                        ? types
                        : types with
                        {
                            UnavailableLibraries = level.UnavailableLibraries,
                        }
                );
            }
        }

        return new FileTypes(
            check.NormalizedPath,
            new EquatableArray<QueryTypes>(queries.ToImmutable()),
            new EquatableArray<DiagnosticInfo>(diagnostics.ToImmutable())
        );
    }

    // The query's types, or null after its first failure is reported.  A parameter whose marker gives a C# type, found
    // by its name ignoring case, has that type, which the message of its failure names it by, with its prefix.  The
    // first failure without its libraries, of a type that a library's row alone gives a C# type, is kept with them.
    private static QueryTypes? TypeQuery(SidecarEntry entry, SqlQuery query, char prefix, Typing typing)
    {
        DiagnosticInfo? withoutLibraryFailure = null;
        var declared = query.Parameters;
        var parameters = ImmutableArray.CreateBuilder<PropertyType>(entry.Parameters.Count);
        foreach (var parameter in entry.Parameters)
        {
            var chosen =
                parameter.Type is { } sidecarType && MarkedParameter(declared, parameter.Name) is { } marked
                    ? Chosen(
                        marked.ClrType!,
                        marked.IsJson,
                        ParamMarker,
                        prefix + marked.Name,
                        sidecarType,
                        MessageSubject.Parameter,
                        parameter.Name,
                        typing
                    )
                    : TypeOf(
                        parameter.Type,
                        MessageSubject.Parameter,
                        parameter.Name,
                        typing,
                        ref withoutLibraryFailure
                    );
            if (chosen is not { } type)
            {
                return null;
            }

            parameters.Add(type);
        }

        if (entry.Columns is not { } entryColumns)
        {
            return new QueryTypes(
                entry.Name,
                new EquatableArray<PropertyType>(parameters.MoveToImmutable()),
                null,
                WithoutLibraryFailure: withoutLibraryFailure
            );
        }

        var columns = ImmutableArray.CreateBuilder<PropertyType>(entryColumns.Count);
        foreach (var column in entryColumns)
        {
            if (TypeColumn(column, query.ColumnMarkers, typing, ref withoutLibraryFailure) is not { } type)
            {
                return null;
            }

            columns.Add(type);
        }

        return new QueryTypes(
            entry.Name,
            new EquatableArray<PropertyType>(parameters.MoveToImmutable()),
            new EquatableArray<PropertyType>(columns.MoveToImmutable()),
            WithoutLibraryFailure: withoutLibraryFailure
        );
    }

    // A column's type: the one its query's marker gives, which the message of its failure names it by; else, unless
    // that marker says -> default, the column types' entry for its source, which the message names by its key; else
    // the type override's or the map's.
    private static PropertyType? TypeColumn(
        SidecarColumn column,
        EquatableArray<ColumnMarker> markers,
        Typing typing,
        ref DiagnosticInfo? withoutLibraryFailure
    )
    {
        var marker = TypeMarkerOf(markers, column.Name);
        if (marker is { ClrType: { } marked })
        {
            return Chosen(
                marked,
                marker.IsJson,
                QueryColumnMarker,
                marker.Name,
                column.Type,
                MessageSubject.Column,
                column.Name,
                typing
            );
        }

        if (marker is null && SourceTypeOf(column, typing.ColumnTypes) is { Type: { } type } source)
        {
            return Chosen(
                type,
                source.IsJson,
                ColumnTypePlaceOf(source.Place),
                source.Key,
                column.Type,
                MessageSubject.Column,
                column.Name,
                typing
            );
        }

        return TypeOf(column.Type, MessageSubject.Column, column.Name, typing, ref withoutLibraryFailure);
    }

    // The query's -- column: marker of the column that gives it a C# type or -> default, or null.
    private static ColumnMarker? TypeMarkerOf(EquatableArray<ColumnMarker> markers, string column)
    {
        for (var index = 0; index < markers.Count; index++)
        {
            var marker = markers[index];
            if ((marker.ClrType is not null || marker.ResetsType) && marker.Names(column))
            {
                return marker;
            }
        }

        return null;
    }

    // The column types' entry for the column's source, or null for a column without a table and a column of origin,
    // which no key names, and for one whose winning entry is default.
    private static ColumnType? SourceTypeOf(SidecarColumn column, EquatableArray<ColumnType> columnTypes) =>
        columnTypes.Count > 0 && column.Origin is { Table: { } table, Column: { } source } origin
            ? ColumnTypeMap.Find(columnTypes, origin.Schema, table, source)
            : null;

    // The place that wrote an entry of the column types, as SQLSRC250 to SQLSRC252 name it.
    private static string ColumnTypePlaceOf(SettingPlace place) =>
        place.Kind switch
        {
            SettingPlaceKind.FileHeader => "a -- column: marker in the file header",
            SettingPlaceKind.Query => QueryColumnMarker,
            SettingPlaceKind.SettingsFile => "the columnTypes of the settings file " + place.Path,
            _ => throw UnexpectedEnumValueException.Of(place.Kind),
        };

    // The query's parameter of the name, ignoring case, when its marker gives it a C# type, or null.
    private static SqlQueryParameter? MarkedParameter(EquatableArray<SqlQueryParameter> declared, string name) =>
        SqlParameterName.IndexOf(declared, name.AsSpan()) is >= 0 and var index && declared[index].ClrType is not null
            ? declared[index]
            : null;

    /// <summary>
    /// The property type of a parameter or column whose C# type a marker or a setting chose, over the type override
    /// and the map, or null after its error is added.  The type keeps the base map's type of its database type beside
    /// it, for its converters, as a type override's does, the key of that database type as its <c>Key</c>, which a
    /// converter's message names, and <paramref name="key" /> as its <c>Mapped</c>, which the model's message names.
    /// </summary>
    /// <param name="clrType">The C# type, as <c>ClrTypeName.Text</c> writes it.</param>
    /// <param name="isJson">Whether the place wrote the word <c>json</c> before the C# type, the JSON opt-in.</param>
    /// <param name="place">Where it was chosen, as <c>SQLSRC250</c> to <c>SQLSRC252</c> name it.</param>
    /// <param name="key">What their messages name as mapped: <c>@author</c>, or the key of a column.</param>
    /// <param name="type">The database type.</param>
    /// <param name="owner"><see cref="MessageSubject.Parameter" /> or <see cref="MessageSubject.Column" />.</param>
    /// <param name="name">The parameter's or the column's name.</param>
    /// <param name="typing">What the typing of the query reads, and where its error goes.</param>
    private static PropertyType? Chosen(
        string clrType,
        bool isJson,
        string place,
        string key,
        SidecarType type,
        string owner,
        string name,
        Typing typing
    )
    {
        DatabaseEngine engine;
        // IDE0010 fails the build here for a member of SidecarTypeShape that this switch does not name.
        switch (type.Shape)
        {
            case SidecarTypeShape.Postgres:
                engine = DatabaseEngine.PostgreSql;
                break;
            case SidecarTypeShape.SqlServer:
                engine = DatabaseEngine.SqlServer;
                break;
            // The family's record serves both engines: its engine is the file's, the one its usable entry is of.
            case SidecarTypeShape.MySql:
                engine = typing.Engine;
                break;
            case SidecarTypeShape.OtherEngine:
                // A type of an engine this version does not know has no base map: its error is the map's, and no
                // library's row gives it a type.
                DiagnosticInfo? none = null;
                return TypeOf(type, owner, name, typing, ref none);
            default:
                throw UnexpectedEnumValueException.Of(type.Shape);
        }

        var mapping = MappingOf(typing.MappedTypes, clrType, key, place);
        if (mapping is { Kind: TypeMappingKind.Mapped, Text: { } text })
        {
            WarnOfPackage(mapping, MessageSubject.Of(owner, name), typing);
            return new PropertyType(
                text,
                mapping.IsValueType,
                mapping.IsPublic,
                mapping.WarningIds,
                KeyOf(type),
                place,
                DatabaseTypeOf(type, typing),
                key,
                ElementIsValueType: mapping.ElementIsValueType,
                IsJson: isJson,
                NullValue: mapping.NullValue
            );
        }

        typing.Diagnostics.Add(Diagnose(mapping, MessageSubject.Of(owner, name), type.Name, typing, engine));
        return null;
    }

    // The key that an entry of the type override for the type would have, which a converter's message names as its
    // database type: of an array of PostgreSQL its element's with [], as the type override finds one.  No caller
    // reaches the arm of OtherEngine, since Chosen returns first; it is named so that the switch is whole.  IDE0072
    // fails the build here for a member of SidecarTypeShape that this switch does not name.
    private static string KeyOf(SidecarType type) =>
        type.Shape switch
        {
            SidecarTypeShape.SqlServer => SqlServerTypeMap.KeyOf((SqlServerType)type),
            SidecarTypeShape.Postgres => PostgresKeyOf((PostgresType)type),
            SidecarTypeShape.MySql => MySqlTypeMap.KeyOf((MySqlType)type),
            SidecarTypeShape.OtherEngine => type.Name,
            _ => throw UnexpectedEnumValueException.Of(type.Shape),
        };

    private static string PostgresKeyOf(PostgresType postgres) =>
        postgres.Element is { } element && postgres.Kind.Equals(SidecarValues.Kind.Array, StringComparison.Ordinal)
            ? PostgresTypeMap.KeyOf(element) + "[]"
            : PostgresTypeMap.KeyOf(postgres);

    // The mapping of a C# type that a level chose for a key, by the compilation's answer for its name.  A found type is
    // written as the resolver wrote it, its short names in full, and keeps the name beside a short name that found a
    // package's type, for SQLSRC284; a failure keeps the name for its message, and the place that chose it in its
    // detail.
    private static TypeMapping MappingOf(EquatableArray<MappedType> mappedTypes, string name, string key, string place)
    {
        var mapped = MappedTypeResolver.Find(mappedTypes, name);
        var status = mapped?.Status ?? MappedTypeStatus.NotFound;
        var kind = status switch
        {
            MappedTypeStatus.Found => TypeMappingKind.Mapped,
            MappedTypeStatus.NotAccessible => TypeMappingKind.MappedTypeNotAccessible,
            MappedTypeStatus.NotAPropertyType => TypeMappingKind.MappedTypeNotAPropertyType,
            MappedTypeStatus.NotFound or MappedTypeStatus.Ambiguous => TypeMappingKind.MappedTypeNotFound,
            _ => throw UnexpectedEnumValueException.Of(status),
        };
        if (kind != TypeMappingKind.Mapped)
        {
            return new TypeMapping(kind, key, name, false, false, EquatableArray<string>.Empty, place);
        }

        var written = mapped!.Package is null ? null : name;
        return new TypeMapping(
            kind,
            key,
            mapped.Text,
            mapped.IsValueType,
            mapped.IsPublic,
            mapped.WarningIds,
            place,
            mapped.Package,
            written,
            ElementIsValueType: mapped.ElementIsValueType,
            NullValue: mapped.NullValue
        );
    }

    // SQLSRC284, a warning, for a found type whose short name found a type that only a package brings.  The column or
    // parameter keeps the type, so the query is still typed.  Its first four arguments are SQLSRC250's.
    private static void WarnOfPackage(TypeMapping mapping, string subject, Typing typing)
    {
        if (mapping.Package is not { } package)
        {
            return;
        }

        typing.Diagnostics.Add(
            DiagnosticInfo.Create(
                SqlDiagnostics.ShortNameFindsAPackagesType,
                typing.Location,
                subject,
                mapping.Key,
                ClrTypeName.AsWritten(mapping.Written ?? ""),
                mapping.Detail ?? "",
                package.ShortName,
                package.FullName,
                package.Assembly
            )
        );
    }

    // The property type of one parameter or column, by the map of its type's engine, or null after its error is
    // added.  A parameter's type that is null is only in a sidecar edited by hand, and describing again mends it; no
    // usable entry holds a type of an engine this version does not know, whose arm is named for the switch to be
    // whole.  A type that a library's row gives keeps beside it the type it has without the library.  When that one
    // fails because the type has no C# type without a library, as PostGIS's geometry has none, the row is kept with
    // nothing beside it, and the failure's diagnostic is the query's withoutLibraryFailure, the first one, for the
    // claims whose output is not Methods.  Any other failure, as of a driver the project lacks, is the type's, and the
    // row is not used.
    private static PropertyType? TypeOf(
        SidecarType? type,
        string owner,
        string name,
        Typing typing,
        ref DiagnosticInfo? withoutLibraryFailure
    )
    {
        if (type is null)
        {
            return NoCSharpType(owner, name, "null", typing);
        }

        TypeMapping mapping;
        TypeMapping? withoutLibrary = null;
        TypeMapping? deferred = null;
        DatabaseEngine engine;
        // IDE0010 fails the build here for a member of SidecarTypeShape that this switch does not name.
        switch (type.Shape)
        {
            case SidecarTypeShape.Postgres:
                var postgres = (PostgresType)type;
                var overrideOf = typing.Lookup?.OfPostgres;
                mapping = PostgresTypeMap.Map(postgres, typing.Drivers.Npgsql.Column, overrideOf, typing.Libraries);
                if (mapping.Library is not null)
                {
                    (mapping, withoutLibrary, deferred) = WithoutTheLibrary(
                        mapping,
                        PostgresTypeMap.Map(postgres, typing.Drivers.Npgsql.Column, overrideOf)
                    );
                }

                engine = DatabaseEngine.PostgreSql;
                break;
            case SidecarTypeShape.SqlServer:
                var sqlServer = (SqlServerType)type;
                var overrideOfSqlServer = typing.Lookup?.OfSqlServer;
                mapping = SqlServerTypeMap.Map(
                    sqlServer,
                    typing.Drivers.SqlClient.Column,
                    overrideOfSqlServer,
                    typing.Libraries
                );
                if (mapping.Library is not null)
                {
                    (mapping, withoutLibrary, deferred) = WithoutTheLibrary(
                        mapping,
                        SqlServerTypeMap.Map(sqlServer, typing.Drivers.SqlClient.Column, overrideOfSqlServer)
                    );
                }

                engine = DatabaseEngine.SqlServer;
                break;
            // No library has a row of the family's types, so the map's answer is the type's.
            case SidecarTypeShape.MySql:
                engine = typing.Engine;
                mapping = MySqlTypeMap.Map((MySqlType)type, engine, typing.Lookup?.OfMySqlFamily);
                break;
            case SidecarTypeShape.OtherEngine:
                return NoCSharpType(owner, name, type.Name, typing);
            default:
                throw UnexpectedEnumValueException.Of(type.Shape);
        }

        if (mapping is { Kind: TypeMappingKind.Mapped, Text: { } text })
        {
            WarnOfPackage(mapping, MessageSubject.Of(owner, name), typing);
            var property = PropertyOf(mapping, text, type, typing);
            if (deferred is not null)
            {
                withoutLibraryFailure ??= Diagnose(
                    deferred,
                    MessageSubject.Of(owner, name),
                    type.Name,
                    typing,
                    engine,
                    IsPostgisAtItsLeaf(type)
                );
                return property with { Library = mapping.Library };
            }

            return withoutLibrary is { Text: { } baseText }
                ? property with
                {
                    Library = mapping.Library,
                    WithoutLibrary = PropertyOf(withoutLibrary, baseText, type, typing),
                }
                : property;
        }

        typing.Diagnostics.Add(
            Diagnose(mapping, MessageSubject.Of(owner, name), type.Name, typing, engine, IsPostgisAtItsLeaf(type))
        );
        return null;
    }

    // SQLSRC246 for a type that has no map, of an engine this version does not know or null, with the help to describe
    // again, which mends it.
    private static PropertyType? NoCSharpType(string owner, string name, string typeName, Typing typing)
    {
        typing.Diagnostics.Add(
            DiagnosticInfo.Create(
                SqlDiagnostics.TypeHasNoCSharpType,
                typing.Location,
                MessageSubject.Of(owner, name),
                typeName,
                TypeDiagnostics.Describe
            )
        );
        return null;
    }

    // A library's mapping beside the one the type has without the library: the library's with that one beside it when
    // it is found; the library's with that failure deferred when the type has no C# type without a library; or else
    // that failure, which is the type's.  NodaTime's rows are all of types that the base map reads, so only a driver's
    // failure reaches one of them, which stays the type's.
    private static (TypeMapping Mapping, TypeMapping? WithoutLibrary, TypeMapping? Deferred) WithoutTheLibrary(
        TypeMapping library,
        TypeMapping withoutLibrary
    )
    {
        if (withoutLibrary.Kind == TypeMappingKind.Mapped)
        {
            return (library, withoutLibrary, null);
        }

        return withoutLibrary.Kind is TypeMappingKind.Unreadable or TypeMappingKind.NeedsSqlServerTypes
            ? (library, null, withoutLibrary)
            : (withoutLibrary, null, null);
    }

    // Whether the type, or the base type that its domains and arrays end in, is one of PostGIS's, whose help names the
    // plugin of NetTopologySuite.  Only that type's failure, Unreadable, is an array's or a domain's own.  False for a
    // record of another engine is the answer, not a fallback: only PostgreSQL has PostGIS.
    private static bool IsPostgisAtItsLeaf(SidecarType type)
    {
        if (type is not PostgresType postgres)
        {
            return false;
        }

        while (true)
        {
            if (
                postgres.Kind.Equals(SidecarValues.Kind.Domain, StringComparison.Ordinal)
                && postgres.Base is { } baseType
            )
            {
                postgres = baseType;
            }
            else if (
                postgres.Kind.Equals(SidecarValues.Kind.Array, StringComparison.Ordinal)
                && postgres.Element is { } element
            )
            {
                postgres = element;
            }
            else
            {
                return LibraryRows.IsPostgis(postgres);
            }
        }
    }

    // The property type of a found mapping.  A type of the map has no place, so the driver reads it as it is; one that
    // a type override, a column type, a marker or a library's row chose has the base map's type beside it, for its
    // converters.
    private static PropertyType PropertyOf(TypeMapping mapping, string text, SidecarType type, Typing typing) =>
        new(
            text,
            mapping.IsValueType,
            mapping.IsPublic,
            mapping.WarningIds,
            mapping.Key,
            mapping.Detail,
            mapping.Detail is null ? null : DatabaseTypeOf(type, typing),
            ElementIsValueType: mapping.Detail is not null && mapping.ElementIsValueType,
            NullValue: mapping.NullValue
        );

    // What the base map alone reads the type as, with no lookup of the override at any level, the element's value
    // type for an array or a domain over one, and whether the type holds JSON.  No caller reaches the arm of
    // OtherEngine, since Chosen and TypeOf return first; it is named so that the switch is whole, and gives what a type
    // with no base map has.  IDE0072 fails the build here for a member of SidecarTypeShape that this switch does not
    // name.
    private static DatabaseType DatabaseTypeOf(SidecarType type, Typing typing) =>
        type.Shape switch
        {
            SidecarTypeShape.SqlServer => SqlServerDatabaseTypeOf((SqlServerType)type, typing),
            SidecarTypeShape.Postgres => PostgresDatabaseTypeOf((PostgresType)type, typing),
            // The map has no row of json, so no type of the family holds JSON.
            SidecarTypeShape.MySql => DatabaseTypeOf(MySqlTypeMap.Map((MySqlType)type, typing.Engine), null),
            SidecarTypeShape.OtherEngine => new DatabaseType(null, false, false),
            _ => throw UnexpectedEnumValueException.Of(type.Shape),
        };

    private static DatabaseType DatabaseTypeOf(TypeMapping mapping, TypeMapping? element) =>
        mapping is { Kind: TypeMappingKind.Mapped, Text: { } text }
            ? new DatabaseType(
                text,
                mapping.IsValueType,
                element is { Kind: TypeMappingKind.Mapped, IsValueType: true }
            )
            : new DatabaseType(null, false, false);

    private static DatabaseType SqlServerDatabaseTypeOf(SqlServerType sqlServer, Typing typing) =>
        DatabaseTypeOf(SqlServerTypeMap.Map(sqlServer, typing.Drivers.SqlClient.Column, null), null) with
        {
            HoldsJson = HoldsJson(sqlServer),
        };

    private static DatabaseType PostgresDatabaseTypeOf(PostgresType postgres, Typing typing)
    {
        var array = postgres;
        while (array.Kind.Equals(SidecarValues.Kind.Domain, StringComparison.Ordinal) && array.Base is { } baseType)
        {
            array = baseType;
        }

        var element =
            array.Kind.Equals(SidecarValues.Kind.Array, StringComparison.Ordinal) && array.Element is { } item
                ? PostgresTypeMap.Map(item, typing.Drivers.Npgsql.Column)
                : null;
        return DatabaseTypeOf(PostgresTypeMap.Map(postgres, typing.Drivers.Npgsql.Column), element) with
        {
            HoldsJson = HoldsJson(
                array.Kind.Equals(SidecarValues.Kind.Array, StringComparison.Ordinal) ? array.Element : array
            ),
        };
    }

    // Whether the type, through the domains it is built on, is json or jsonb of pg_catalog, by its internal name
    // ignoring case, as the base map's rows are found.
    private static bool HoldsJson(PostgresType? type)
    {
        while (type is not null && type.Kind.Equals(SidecarValues.Kind.Domain, StringComparison.Ordinal))
        {
            type = type.Base;
        }

        return type is not null
            && PostgresTypeMap.IsSystemType(type)
            && (
                type.InternalName.Equals("json", StringComparison.OrdinalIgnoreCase)
                || type.InternalName.Equals("jsonb", StringComparison.OrdinalIgnoreCase)
            );
    }

    // Whether the type is SQL Server's json, by its base name ignoring case: an alias type's name is the system type it
    // is an alias of, and a CLR type, whose user type names an assembly, is never json.
    private static bool HoldsJson(SqlServerType type) =>
        string.IsNullOrEmpty(type.UserType?.AssemblyQualifiedName)
        && SqlServerTypeMap.BaseName(type.Name).Equals("json", StringComparison.OrdinalIgnoreCase);

    private static DiagnosticInfo Diagnose(
        TypeMapping failure,
        string subject,
        string typeName,
        Typing typing,
        DatabaseEngine engine,
        bool isPostgis = false
    ) =>
        TypeDiagnostics.Diagnose(
            failure,
            subject,
            typeName,
            engine,
            typing.Location,
            typing.Drivers,
            typing.MappedTypes,
            isPostgis
        );

    // The lookup of the type override for the markers, of the file's engine's entries, the merged column types, and
    // the libraries that are on, made once for each distinct level of markers, by reference: a query without markers
    // of its own holds its file header's level.  No lookup for an empty map.  A map of defaults alone is asked, since a
    // default of an array's own key maps nothing and is reported.  This method makes the type override's lookup, with
    // its engine's delegate alone, the merged column types and the libraries once for each distinct level of markers,
    // never for each query or type.
    private static LevelTypes LevelTypesOf(
        SettingsLevel markers,
        FileTypesInput input,
        DatabaseEngine engine,
        List<(SettingsLevel Markers, LevelTypes Types)> levels
    )
    {
        foreach (var (level, types) in levels)
        {
            if (ReferenceEquals(level, markers))
            {
                return types;
            }
        }

        var map = QuerySettings.ResolveTypeOverrides(markers, input.Level, engine);
        var (libraries, unavailable) = LibrariesOf(
            QuerySettings.ResolveLibraries(markers, input.Level),
            input.LibraryProbe,
            engine
        );
        var made = new LevelTypes(
            map.Count > 0 ? new OverrideLookup(map, input.MappedTypes, engine) : null,
            QuerySettings.ResolveColumnTypes(markers, input.Level),
            libraries,
            unavailable
        );
        levels.Add((markers, made));
        return made;
    }

    // The rows of the libraries that are on and that the project can use, or null when there are none, and the winning
    // entry of each library that is on and that it cannot use.  A library is on when its winning entry says on, or when
    // none or a default wins and the probe's default for the engine is on, which it is only for a library the project
    // can use.
    private static (LibraryRows? Rows, EquatableArray<LibrarySetting> Unavailable) LibrariesOf(
        EquatableArray<LibrarySetting> entries,
        LibraryProbe probe,
        DatabaseEngine engine
    )
    {
        List<SqlLibrary>? on = null;
        ImmutableArray<LibrarySetting>.Builder? unavailable = null;
        foreach (var library in AllLibraries)
        {
            var entry = LibrarySettings.Find(entries, library);
            var state = entry?.State ?? LibraryState.Default;
            if (state == LibraryState.Default)
            {
                state = probe.DefaultOf(library, engine);
            }

            if (state != LibraryState.On)
            {
                continue;
            }

            if (probe.IsAvailable(library, engine))
            {
                (on ??= []).Add(library);
            }
            else
            {
                // A default is on only where the library is available, so an entry of on won.
                (unavailable ??= ImmutableArray.CreateBuilder<LibrarySetting>()).Add(entry!);
            }
        }

        var rows = on is not null ? LibraryRows.Of(on) : null;
        return (
            rows,
            unavailable is null
                ? EquatableArray<LibrarySetting>.Empty
                : new EquatableArray<LibrarySetting>(unavailable.ToImmutable())
        );
    }

    // What one level of markers gives the typing of its queries: the lookup of the type override, the column types,
    // empty when no level has any, the rows of the libraries that are on, and the entries of those that are on but
    // that the project cannot use.
    private readonly record struct LevelTypes(
        OverrideLookup? Lookup,
        EquatableArray<ColumnType> ColumnTypes,
        LibraryRows? Libraries,
        EquatableArray<LibrarySetting> UnavailableLibraries
    );

    // What the typing of one query reads, and where its error goes.  Drivers are the probes of the referenced drivers,
    // whose columns choose each map's and whose versions the messages name, Engine the file's, ColumnTypes the merged
    // column types of the query's level of markers, Libraries the rows of its libraries that are on, and MappedTypes
    // the compilation's answers for every C# type that a level or a marker chose.
    private readonly record struct Typing(
        ReferencedDrivers Drivers,
        DatabaseEngine Engine,
        OverrideLookup? Lookup,
        EquatableArray<ColumnType> ColumnTypes,
        LibraryRows? Libraries,
        EquatableArray<MappedType> MappedTypes,
        LocationInfo Location,
        ImmutableArray<DiagnosticInfo>.Builder Diagnostics
    );

    /// <summary>
    /// The type override's answer for a type, at one level of the map's walk.  For a type of PostgreSQL: for an array,
    /// the entry of its element's key with <c>[]</c>, and for any other type, the entry of its key, each then, for a
    /// type of an extension outside <c>pg_catalog</c>, of its bare name.  For a type of SQL Server, MySQL or MariaDB:
    /// the entry of the key the map asks, with no rule for an array or an extension, which those engines have none of.
    /// A key whose winning entry is <c>default</c> has none, so the walk goes on as for a key without an entry.  An
    /// entry's type is the one the compilation resolved, written with its short names in full, or the failure of its
    /// status.
    /// </summary>
    /// <remarks>
    /// An array is found by its element's key with <c>[]</c> alone, in every schema, and never by its own key, its
    /// name in the catalog.  For an array of <c>pg_catalog</c> the two are one: <c>_int4</c> and
    /// <c>pg_catalog._pg_class</c> are read as <c>int4[]</c> and <c>pg_class[]</c>, so no map holds its own.  An
    /// array of another schema keeps its own key, <c>public._user_status</c>, which is another key than
    /// <c>public.user_status[]</c> and could name a type of that name that is no array.  An entry of it that wins,
    /// <c>default</c> included, is the array's failure, <see cref="TypeMappingKind.ArrayNamedByItsOwnKey" />, which
    /// names the key to write.  An array without its element has no key to write, and is left to the base map.
    /// </remarks>
    private sealed class OverrideLookup
    {
        private readonly EquatableArray<TypeOverride> _map;
        private readonly EquatableArray<MappedType> _mappedTypes;

        // The map is of one engine's entries, so the lookup makes the delegate of that engine alone, once.
        public OverrideLookup(
            EquatableArray<TypeOverride> map,
            EquatableArray<MappedType> mappedTypes,
            DatabaseEngine engine
        )
        {
            _map = map;
            _mappedTypes = mappedTypes;
            OfPostgres = engine switch
            {
                DatabaseEngine.PostgreSql => Find,
                DatabaseEngine.SqlServer => null,
                DatabaseEngine.MySql or DatabaseEngine.MariaDb => null,
                _ => throw UnexpectedEnumValueException.Of(engine),
            };
            OfSqlServer = engine switch
            {
                DatabaseEngine.PostgreSql => null,
                DatabaseEngine.SqlServer => Find,
                DatabaseEngine.MySql or DatabaseEngine.MariaDb => null,
                _ => throw UnexpectedEnumValueException.Of(engine),
            };
            OfMySqlFamily = engine switch
            {
                DatabaseEngine.PostgreSql => null,
                DatabaseEngine.SqlServer => null,
                DatabaseEngine.MySql or DatabaseEngine.MariaDb => Find,
                _ => throw UnexpectedEnumValueException.Of(engine),
            };
        }

        /// <summary>The lookup of a PostgreSQL file's types, or null in a file of another engine.</summary>
        public PostgresOverrideOf? OfPostgres { get; }

        /// <summary>The lookup of a SQL Server file's types, or null in a file of another engine.</summary>
        public SqlServerOverrideOf? OfSqlServer { get; }

        /// <summary>The lookup of a MySQL or MariaDB file's types, or null in a file of another engine.</summary>
        public MySqlOverrideOf? OfMySqlFamily { get; }

        public TypeMapping? Find(PostgresType type)
        {
            if (!type.Kind.Equals(SidecarValues.Kind.Array, StringComparison.Ordinal))
            {
                return EntryOf(type, string.Empty) is { } entry ? EntryMapping(entry) : null;
            }

            if (type.Element is not { } element)
            {
                return null;
            }

            if (TypeOverrideMap.Winner(_map, PostgresTypeMap.KeyOf(type)) is { } own)
            {
                return new TypeMapping(
                    TypeMappingKind.ArrayNamedByItsOwnKey,
                    own.Key,
                    PostgresTypeMap.KeyOf(element) + "[]",
                    false,
                    false,
                    EquatableArray<string>.Empty,
                    PlaceOf(own.Place)
                );
            }

            return EntryOf(element, "[]") is { } ofElement ? EntryMapping(ofElement) : null;
        }

        // The entry of a key of SQL Server or of the MySQL family, which has no rule for an array or an extension.
        public TypeMapping? Find(string key) =>
            TypeOverrideMap.Find(_map, key) is { } entry ? EntryMapping(entry) : null;

        // The entry of the type's key with the suffix, or for a type of an extension, of its bare name with it:
        // citext[] as well as public.citext[].  A key longer than the name is qualified.
        private TypeOverride? EntryOf(PostgresType type, string suffix)
        {
            var key = PostgresTypeMap.KeyOf(type);
            var bare = TypeKeyText.WritePart(type.InternalName);
            return TypeOverrideMap.Find(_map, key + suffix)
                ?? (key.Length > bare.Length && IsExtension(type) ? TypeOverrideMap.Find(_map, bare + suffix) : null);
        }

        private static bool IsExtension(PostgresType type) =>
            type.Kind.Equals(SidecarValues.Kind.Base, StringComparison.Ordinal)
            && TypeKeyNames.IsExtension(type.InternalName);

        private TypeMapping? EntryMapping(TypeOverride entry) =>
            entry.Type is { } name ? MappingOf(_mappedTypes, name, entry.Key, PlaceOf(entry.Place)) : null;

        // The place that wrote an entry, as SQLSRC250 to SQLSRC252 and SQLSRC261 name it.
        private static string PlaceOf(SettingPlace place) =>
            place.Kind switch
            {
                SettingPlaceKind.FileHeader => "a -- type-override: marker in the file header",
                SettingPlaceKind.Query => "a -- type-override: marker of the query",
                SettingPlaceKind.SettingsFile => "the typeOverrides of the settings file " + place.Path,
                _ => throw UnexpectedEnumValueException.Of(place.Kind),
            };
    }
}
