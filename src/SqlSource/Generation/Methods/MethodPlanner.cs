using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SqlSource.Diagnostics;
using SqlSource.Generation.Converters;
using SqlSource.Generation.Emitting;
using SqlSource.Generation.Models;
using SqlSource.Generation.Placement;
using SqlSource.Generation.Repositories;
using SqlSource.Generation.Types;
using SqlSource.Parsing;
using SqlSource.Parsing.Tokens;
using SqlSource.Settings;
using SqlSource.Settings.ClrTypes;
using SqlSource.Settings.Libraries;

namespace SqlSource.Generation.Methods;

/// <summary>
/// Decides which queries of one type get a method, and what each method is written from, with the problems of those
/// that cannot have one: <c>SQLSRC123</c> for a method that cannot take or return its internal models,
/// <c>SQLSRC272</c>, <c>SQLSRC274</c>, <c>SQLSRC275</c> and <c>SQLSRC298</c>, the errors of a query's SQL that are only
/// a method's (<see cref="SqlQuery.MethodErrors" />), and, from <see cref="ConversionPlanner" />, <c>SQLSRC279</c>,
/// <c>SQLSRC280</c> and <c>SQLSRC283</c>, and <c>SQLSRC277</c> and <c>SQLSRC278</c> for a converter of a referenced
/// assembly.  <c>SQLSRC297</c> reports an isolation level that a collection method's database does not have, and costs
/// the query only its collection methods.  It also reports <c>SQLSRC281</c> for a library that is on for a query and
/// that the project cannot use, which leaves the query its method, with the base map's types: at a marker as a
/// diagnostic, and for a settings file as a <see cref="SettingsFileLibraryUse" />, which is located at the end.  A
/// query that uses a library older than its floor gets no method and keeps the problems it has: the project gets
/// <c>SQLSRC282</c> from the libraries that the type's queries use.  A type with a query whose output is
/// <see cref="OutputKind.Repository" /> gets the problems of its connection, <c>SQLSRC028</c> to <c>SQLSRC034</c>,
/// <c>SQLSRC036</c> and <c>SQLSRC039</c>, from <see cref="ConnectionResolver" />, and such a query gets an instance
/// method on the type only when its database has a connection, each method from the source of its synchrony: a
/// synchronous one has none when the database's one source returns a task, which is <c>SQLSRC299</c> and costs the
/// query that method alone.  Such a type gets its interface unless it is off, <c>SQLSRC037</c> reports that its name is
/// no identifier, or <c>SQLSRC035</c> that it is taken.
/// </summary>
internal static class MethodPlanner
{
    /// <summary>What ends the name of a type's extension class, after the type's name.</summary>
    internal const string ExtensionsSuffix = "Extensions";

    /// <summary>
    /// The methods of the type: one for each query of a file it can use whose output is
    /// <see cref="OutputKind.Methods" />, or <see cref="OutputKind.Repository" /> when its database has a connection,
    /// whose entry has the models it needs, whose shape, name, tokens and converters a method can have, whose engine's
    /// driver the project references at or above the floor, and which uses no library older than its floor.  A type
    /// with a diagnostic of its own, or with no file, has none.
    /// </summary>
    public static TypeMethods Plan(MethodsInput input)
    {
        var typeQueries = input.Type;
        var type = typeQueries.Type.Type;
        var key = HintName.NameOf(type);
        var methods = ImmutableArray.CreateBuilder<QueryMethod>();
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
        var libraryUses = ImmutableArray.CreateBuilder<SettingsFileLibraryUse>();
        var engines = MethodEngines.None;
        var warningIds = new SortedSet<string>(StringComparer.Ordinal);
        // Made only when a first library is added, so that a type that uses none allocates nothing for them.
        SortedSet<SqlLibrary>? conversionLibraries = null;
        HashSet<LibraryUse>? usedLibraries = null;
        IReadOnlyList<NestedClassPlacement> nestedClasses = [];
        string? interfaceName = null;
        if (typeQueries.Type.Diagnostics.Count == 0 && typeQueries.Files.Count > 0)
        {
            interfaceName = InterfaceNameOf(input, diagnostics);
            engines = Collect(
                input,
                key,
                interfaceName,
                methods,
                diagnostics,
                libraryUses,
                warningIds,
                ref conversionLibraries,
                ref usedLibraries,
                out nestedClasses
            );
        }

        var (extensionClassIsPublic, usedClasses, hasProtected) = HostsOf(methods, nestedClasses);
        return new TypeMethods(
            key,
            HintName.ForMethods(typeQueries.HintName),
            type.NamespaceValue,
            type.Namespace,
            type.Types,
            type.Name + ExtensionsSuffix,
            extensionClassIsPublic,
            interfaceName,
            interfaceName is not null && type.IsPublic,
            usedClasses,
            type.IsSealed && hasProtected,
            type.AttributeLocation,
            new EquatableArray<QueryMethod>(methods.ToImmutable()),
            new EquatableArray<DiagnosticInfo>(diagnostics.ToImmutable()),
            new EquatableArray<SettingsFileLibraryUse>(libraryUses.ToImmutable()),
            engines,
            new EquatableArray<string>(warningIds.ToImmutableArray()),
            MethodLibraries.ToValues(conversionLibraries),
            usedLibraries is null
                ? EquatableArray<LibraryUse>.Empty
                : new EquatableArray<LibraryUse>(
                    usedLibraries.OrderBy(static use => use, LibraryUse.Order).ToImmutableArray()
                )
        );
    }

    /// <summary>
    /// The problems of every type's methods, each once, by the place, the id and the text: two types that claim one
    /// file plan its queries alike.  A problem that names the type stays one for each type.
    /// </summary>
    public static EquatableArray<DiagnosticInfo> Distinct(ImmutableArray<EquatableArray<DiagnosticInfo>> diagnostics) =>
        new(
            diagnostics
                .SelectMany(static each => each)
                .OrderBy(static diagnostic => diagnostic.Location.Path, StringComparer.Ordinal)
                .ThenBy(static diagnostic => diagnostic.Location.Span.Start)
                .ThenBy(static diagnostic => diagnostic.Descriptor.Id, StringComparer.Ordinal)
                .ThenBy(static diagnostic => string.Join("\n", diagnostic.Arguments), StringComparer.Ordinal)
                .Distinct()
                .ToImmutableArray()
        );

    // The name of the type's repository interface: none for a type that claims no repository query, whose interface
    // is off, or that is static, which cannot implement one and has its own problem; none, with SQLSRC037 at the
    // attribute, when the attribute names it with no identifier, and with SQLSRC035 when something of the compilation
    // or of the type takes the name.  MethodConflicts compares it with what SqlSource writes beside it.  A type whose
    // every repository method fails still gets it.
    private static string? InterfaceNameOf(MethodsInput input, ImmutableArray<DiagnosticInfo>.Builder diagnostics)
    {
        var type = input.Type.Type.Type;
        if (input.Repository is not { InterfaceOn: true } shape || type.IsStatic)
        {
            return null;
        }

        // A name the attribute writes that is no identifier would break the generated file.  A keyword is one, and
        // is written after an @.
        if (type.InterfaceName is { } written && !SqlIdentifier.IsValid(written))
        {
            diagnostics.Add(
                DiagnosticInfo.Create(
                    SqlDiagnostics.RepositoryInterfaceNameNotValid,
                    type.AttributeLocation,
                    PlacementChecks.NameOf(type),
                    written
                )
            );
            return null;
        }

        if ((shape.InterfaceTakenBy ?? MethodNameChecks.TakenInTheType(type, shape.InterfaceName)) is { } takenBy)
        {
            diagnostics.Add(
                DiagnosticInfo.Create(
                    SqlDiagnostics.RepositoryInterfaceNameTaken,
                    type.AttributeLocation,
                    PlacementChecks.NameOf(type),
                    shape.InterfaceName,
                    takenBy
                )
            );
            return null;
        }

        return shape.InterfaceName;
    }

    // What the planned methods' hosts give their file: whether the extension class is public, as its widest method is,
    // the nested classes that hold a method, in the placement's order, and whether a method on the type or such a
    // class is protected.
    private static (
        bool ExtensionClassIsPublic,
        EquatableArray<NestedClassPlacement> NestedClasses,
        bool HasProtected
    ) HostsOf(ImmutableArray<QueryMethod>.Builder methods, IReadOnlyList<NestedClassPlacement> nestedClasses)
    {
        var hosts = methods.Select(static method => method.Host).ToList();
        var isPublic = hosts.Exists(static host => host is { IsExtension: true, Accessibility: Visibility.Public });
        var hasProtected = hosts.Exists(static host =>
            host is { Location: MemberLocation.Class, Accessibility: Visibility.Protected }
        );
        var used = nestedClasses
            .Where(nestedClass =>
                hosts.Exists(host => string.Equals(host.NestedClass, nestedClass.Name, StringComparison.Ordinal))
            )
            .ToImmutableArray();
        if (used.IsEmpty)
        {
            return (isPublic, EquatableArray<NestedClassPlacement>.Empty, hasProtected);
        }

        hasProtected |= used.Any(static nestedClass => nestedClass.Visibility == Visibility.Protected);
        return (isPublic, new EquatableArray<NestedClassPlacement>(used), hasProtected);
    }

    private static MethodEngines Collect(
        MethodsInput input,
        string key,
        string? interfaceName,
        ImmutableArray<QueryMethod>.Builder methods,
        ImmutableArray<DiagnosticInfo>.Builder diagnostics,
        ImmutableArray<SettingsFileLibraryUse>.Builder libraryUses,
        SortedSet<string> warningIds,
        ref SortedSet<SqlLibrary>? conversionLibraries,
        ref HashSet<LibraryUse>? usedLibraries,
        out IReadOnlyList<NestedClassPlacement> nestedClasses
    )
    {
        var typeQueries = input.Type;
        // The type's file reports the placement's problems; this runs it on the same input, so the two files agree.
        var queries = UsableQueries.Of(typeQueries, null);
        nestedClasses = queries.Placement.NestedClasses;
        var written = WrittenNames(queries);
        var planned = new List<Planned>();
        var engines = MethodEngines.None;
        var served = new ServedConverters(input.Converters);
        // The type's repository is resolved once, before its queries, and only when it has a repository query.
        ConnectionResolution? resolution = null;
        if (input.Repository is { } shape && NeededDatabases(input, queries) is { } needed)
        {
            resolution = ConnectionResolver.Resolve(typeQueries.Type.Type, shape, needed);
            // The resolution's diagnostics go into TypeMethods.Diagnostics, never TargetType.Diagnostics, which would
            // cost the type its other files.  See docs/architecture/generator.md#query-methods.
            diagnostics.AddRange(resolution.Diagnostics);
        }

        foreach (var usable in queries)
        {
            if (!usable.Settings.Output.HasMethod())
            {
                continue;
            }

            // Only the query of a file an engine describes has an entry, so only it can have a method or need a
            // driver.
            var file = typeQueries.Files[usable.FileIndex];
            if (file.Engine is not { } engine)
            {
                continue;
            }

            engines |= engine.ToMethodEngines();
            // A repository query's connection is its database's, or none when the resolution failed it, whose problem
            // the type has reported above.
            var connection =
                usable.Settings.Output == OutputKind.Repository
                    ? ConnectionOf(resolution, DatabaseOf(typeQueries, usable, file))
                    : null;
            var context = new QueryContext(input, key, file, engine, usable, connection, interfaceName);
            MethodLibraries.AddUnavailableLibraries(input, engine, usable, diagnostics, libraryUses);
            var target = ConverterTargetsExtensions.Of(engine, input.Drivers.PostgresAtLeast10);
            if (Plan(context, written, queries, target, served.Of(target), ref usedLibraries) is { } plan)
            {
                planned.Add(plan);
            }
        }

        AddPlanned(planned, methods, diagnostics, warningIds, ref conversionLibraries);
        return engines;
    }

    // The databases of the type's repository queries in a file an engine describes, by the query's markers and its
    // file's level, else its dialect's name, each once by DatabaseName.Comparer, in the order of the queries, with its
    // first query's spelling and engine, or null when there is none, so that a type without one allocates nothing.  A
    // database takes parameters when one of its queries has an input model, as TryReadInput reads it.  A query of any
    // other file has no entry, so it needs no connection.
    private static List<NeededDatabase>? NeededDatabases(MethodsInput input, UsableQuerySequence queries)
    {
        var typeQueries = input.Type;
        List<NeededDatabase>? needed = null;
        foreach (var usable in queries)
        {
            var file = typeQueries.Files[usable.FileIndex];
            if (usable.Settings.Output != OutputKind.Repository || file.Engine is not { } engine)
            {
                continue;
            }

            var name = DatabaseOf(typeQueries, usable, file);
            var takesParameters =
                input.Files[usable.FileIndex].Find(usable.QueryIndex, usable.Query.Name) is { Input: not null };
            needed ??= [];
            var index = needed.FindIndex(database => DatabaseName.Comparer.Equals(database.Name, name));
            if (index < 0)
            {
                needed.Add(new NeededDatabase(name, engine, takesParameters));
            }
            else if (takesParameters && !needed[index].TakesParameters)
            {
                needed[index] = needed[index] with { TakesParameters = true };
            }
        }

        return needed;
    }

    // The query's database, by its markers and its file's level, else its dialect's name.
    private static string DatabaseOf(TypeQueries typeQueries, UsableQuery usable, ParsedSqlFile file) =>
        QuerySettings.ResolveDatabase(
            usable.Query.Markers,
            typeQueries.FileSettings[usable.FileIndex],
            SqlDialectName.Canonical(file.DialectChoice.Dialect)
        );

    // The connection of the database, by DatabaseName.Comparer, or null when the resolution failed it, or there is
    // none, for a type whose shape the step did not find.
    private static ResolvedConnection? ConnectionOf(ConnectionResolution? resolution, string database)
    {
        if (
            resolution is null
            || resolution.FailedDatabases.Any(failed => DatabaseName.Comparer.Equals(failed, database))
        )
        {
            return null;
        }

        return resolution.Sources.FirstOrDefault(resolved => DatabaseName.Comparer.Equals(resolved.Database, database));
    }

    // The names of the members the type's file writes for the queries that have no method: each one's constant
    // or token method, with the nested class that holds it, or null for one on the type itself.
    private static HashSet<(string? NestedClass, string Name)> WrittenNames(UsableQuerySequence queries)
    {
        var names = new HashSet<(string? NestedClass, string Name)>();
        foreach (var usable in queries)
        {
            if (!usable.Settings.Output.HasMethod())
            {
                _ = names.Add((usable.Placement.NestedClass, usable.Query.Name));
            }
        }

        return names;
    }

    // The host that the query's placement gives its method: in a nested class, a public method of it.
    private static MethodHost HostOf(QueryPlacement placement) =>
        placement.Location switch
        {
            MemberLocation.NestedClass => new MethodHost(
                Visibility.Public,
                MemberLocation.NestedClass,
                placement.NestedClass
            ),
            MemberLocation.Class or MemberLocation.ExtensionClass => new MethodHost(
                placement.Visibility,
                placement.Location,
                null
            ),
            _ => throw UnexpectedEnumValueException.Of(placement.Location),
        };

    // The plan of one query whose output has a method, or null when it gets nothing and reports nothing here.  Every
    // problem of its SQL, of SQLSRC123, SQLSRC272, SQLSRC275, SQLSRC298, SQLSRC274 and of its converters that the query
    // has is reported, and any one leaves it no method.  SQLSRC299 is reported beside them, and leaves it only the
    // methods of its other form, or none when it has no other.  Each name of its methods, by its method-type, is
    // checked, with the source of its form.  Its
    // conversions see the converters of the type's slice that serve its target.  The libraries it uses are added to the
    // type's, and one older than its floor leaves it no method, beside its problems, which stay true once the library
    // is updated.  A repository query without a connection gets no method either, beside its problems.
    private static Planned? Plan(
        QueryContext context,
        HashSet<(string? NestedClass, string Name)> written,
        UsableQuerySequence queries,
        ConverterTargets target,
        EquatableArray<Converter> converters,
        ref HashSet<LibraryUse>? usedLibraries
    )
    {
        var (input, _, file, engine, usable, connection, interfaceName) = context;
        var (_, queryIndex, query, settings, placement) = usable;
        // A query without models has its own error already, reported by its file.  Its SQL's own errors need no
        // models, so it gets them before it is described.
        if (input.Files[usable.FileIndex].Find(queryIndex, query.Name) is not { } models)
        {
            return query.MethodErrors.Count == 0
                ? null
                : new Planned([.. query.MethodErrors], query.Name, query.NameLocation, [], false, []);
        }

        var problems = new List<DiagnosticInfo>(query.MethodErrors);
        // Its models' assignments are looked for only where its visibility needs them public, so a method that is not
        // refused costs one switch.
        var type = input.Type.Type.Type;
        if (
            PlacementChecks.MethodModelsReason(type, placement.Location, placement.Visibility) is { } modelsReason
            && HasInternalModel(context, models)
            && ModelsNotFit(type, usable, queries, modelsReason) is { } refusal
        )
        {
            problems.Add(refusal);
        }

        var shape = query.Shape ?? (models.Output is null ? ResultShape.RowCount : ResultShape.Many);
        if ((shape is ResultShape.One or ResultShape.OneOptional or ResultShape.Many) && models.Output is null)
        {
            problems.Add(
                DiagnosticInfo.Create(
                    SqlDiagnostics.QueryShapeNeedsRows,
                    query.NameLocation,
                    query.Name,
                    ShapeName(shape)
                )
            );
        }

        var forms = FormsOf(query, settings, shape, models.Input is not null, connection, problems, out var lostForm);
        problems.AddRange(FindTokenProblems(query, forms));
        var host = HostOf(placement);
        var taken = new HashSet<MethodForm>();
        foreach (var form in forms)
        {
            var reason =
                MethodNameChecks.FindTakenReason(input, form.Name, host, written, queries.Placement.NestedClasses)
                ?? MethodNameChecks.FindTakenBySource(form.Source, form.Name)
                ?? MethodNameChecks.FindTakenByInterface(
                    input.Type.Type.Type,
                    interfaceName,
                    form.Source,
                    host,
                    form.Name
                );
            if (reason is not null)
            {
                _ = taken.Add(form);
                problems.Add(
                    DiagnosticInfo.Create(
                        SqlDiagnostics.MethodNameTaken,
                        query.NameLocation,
                        query.Name,
                        form.Name,
                        reason
                    )
                );
            }
        }

        // The query's models are read whatever its other problems, so that it gets every problem of its converters too.
        // A query whose driver is missing gets no method, which SQLSRC273 says, so its converters are not decided.
        var isUsable = input.Drivers.Allows(engine);
        var reading = new Reading(
            isUsable,
            new ConversionContext(
                engine,
                target,
                converters,
                query.NameLocation,
                problems,
                input.Drivers.SqlServerSpatial
            )
        );
        var hasInput = TryReadInput(context, models, reading, out var methodInput);
        var hasOutput = TryReadOutput(context, models, reading, out var methodOutput);
        // The arguments of a form are known only once its input is read, so the one name that depends on them is
        // checked here, with every form's real argument list.  A query whose input was not read has its own problem.
        if (hasInput)
        {
            problems.AddRange(MethodNameChecks.FindFinalizeProblems(query, forms, taken, methodInput, host));
        }

        // SQLSRC282, for the project, says why a query that uses a library below its floor has no method.
        var isBelowTheFloor = MethodLibraries.AddUsedLibraries(
            input,
            engine,
            models,
            methodInput,
            methodOutput,
            ref usedLibraries
        );
        // A query that gets no method takes no name, so it is compared with the other methods' only once it has one.
        // SQLSRC299, which cost it a form, is the one problem that leaves it the others, and it has none left only
        // when that form was its only one.
        var hasNoConnection = settings.Output == OutputKind.Repository && connection is null;
        var stops = problems.Count > (lostForm ? 1 : 0) || forms.Count == 0;
        if (stops || !hasInput || !hasOutput || isBelowTheFloor || hasNoConnection)
        {
            return new Planned(problems, query.Name, query.NameLocation, [], false, []);
        }

        var first = FirstMethodForm(forms);
        var method = new QueryMethod(
            first.Name,
            query.Name,
            TypeEmitter.GetSummaryXml(query, file.FileName),
            shape,
            settings.CollectionType,
            engine,
            settings.KeepComments ? query.KeptSegments ?? query.Segments : query.Segments,
            settings.ValidateTokens,
            settings.UseArrayPool,
            settings.PadsLists,
            methodInput,
            methodOutput,
            query.NameLocation
        )
        {
            Host = host,
            Source = first.Source,
            Synchrony = first.Synchrony,
            OpensConnection = settings.OpensConnection,
        };
        return new Planned(
            problems,
            query.Name,
            query.NameLocation,
            MethodsOf(method, forms, query.Segments, settings, problems),
            isUsable,
            WarningIdsOf(models, methodInput, methodOutput)
        );
    }

    // The forms of the query's methods, in their order, by its method-type and MethodNames: under sync a synchronous
    // method named as the query, under async an asynchronous one, and under both the two, the asynchronous one named
    // with Async.  Each form has its collection method too, when the query has one.  A stream has no synchronous
    // method: under both it keeps its asynchronous one, and its synchronous form is its collection method's alone,
    // which reads an array and needs no stream, when it takes items; under sync it gets SQLSRC298 and none, so that it
    // takes no name.  A repository query's form has the source of its synchrony, and its synchronous form, when its
    // database's one source returns a task, is lost with SQLSRC299, which lostForm says.
    private static List<MethodForm> FormsOf(
        SqlQuery query,
        QuerySettings settings,
        ResultShape shape,
        bool takesItems,
        ResolvedConnection? connection,
        List<DiagnosticInfo> problems,
        out bool lostForm
    )
    {
        var forms = new List<MethodForm>(2);
        lostForm = false;
        var streams = shape == ResultShape.Many && settings.CollectionType == CollectionKind.IAsyncEnumerable;
        if (streams && settings.MethodType == MethodType.Sync)
        {
            problems.Add(DiagnosticInfo.Create(SqlDiagnostics.StreamNeedsAsyncMethod, query.NameLocation, query.Name));
            return forms;
        }

        if (MethodNames.HasSynchronous(settings) && (!streams || (settings.CollectionMethod && takesItems)))
        {
            if (connection is not null && connection.SourceFor(MethodSynchrony.Synchronous) is null)
            {
                problems.Add(
                    DiagnosticInfo.Create(
                        SqlDiagnostics.SynchronousMethodHasNoConnection,
                        query.NameLocation,
                        query.Name,
                        connection.Database,
                        connection.Asynchronous.TypeName,
                        connection.Asynchronous.MemberName
                    )
                );
                lostForm = true;
            }
            else
            {
                forms.Add(
                    new MethodForm(
                        MethodSynchrony.Synchronous,
                        query.Name,
                        HasQueryMethod: !streams,
                        connection?.SourceFor(MethodSynchrony.Synchronous)
                    )
                );
            }
        }

        if (MethodNames.HasAsynchronous(settings))
        {
            forms.Add(
                new MethodForm(
                    MethodSynchrony.Asynchronous,
                    MethodNames.AsyncNameOf(query.Name, settings),
                    HasQueryMethod: true,
                    connection?.SourceFor(MethodSynchrony.Asynchronous)
                )
            );
        }

        return forms;
    }

    // The first form that has a query method, which every query with a form has: a form of its collection method alone
    // is a stream's synchronous one, beside its asynchronous stream.
    private static MethodForm FirstMethodForm(List<MethodForm> forms)
    {
        foreach (var form in forms)
        {
            if (form.HasQueryMethod)
            {
                return form;
            }
        }

        throw new InvalidOperationException("A query's forms have no query method.");
    }

    // The query's methods: one of each form that has a query method, the first of which is the method, and after them
    // a collection method of each form, in the same order, when the query has one, each with its form's source.
    private static ImmutableArray<QueryMethod> MethodsOf(
        QueryMethod method,
        List<MethodForm> forms,
        EquatableArray<SqlSegment> plainSegments,
        QuerySettings settings,
        List<DiagnosticInfo> problems
    )
    {
        var methods = ImmutableArray.CreateBuilder<QueryMethod>(forms.Count * 2);
        foreach (var form in forms)
        {
            if (form.HasQueryMethod)
            {
                methods.Add(
                    methods.Count == 0
                        ? method
                        : method with
                        {
                            Name = form.Name,
                            Synchrony = form.Synchrony,
                            Source = form.Source,
                        }
                );
            }
        }

        if (CollectionMethodOf(method, plainSegments, settings, problems) is { } collection)
        {
            foreach (var form in forms)
            {
                methods.Add(collection with { Name = form.Name, Synchrony = form.Synchrony, Source = form.Source });
            }
        }

        return methods.ToImmutable();
    }

    // The collection method of the query, without its form's name and synchrony, when the query asks for one and takes
    // parameters, which are the items, or null.  Each has the name of a method of its query of the same synchrony, or,
    // for a stream's synchronous one, the name that method would have, which the query's names are checked with.  It
    // reads its rows into an array where the query method streams them.  An isolation level that the query's database
    // does not have costs the query only these methods, and is reported as a problem that does not stop the query's
    // own.  Npgsql refuses a batch command whose text ends in a line comment after its final semicolon, which
    // keep-comments can leave, so a PostgreSQL collection method sends the query's SQL without comments, plainSegments.
    private static QueryMethod? CollectionMethodOf(
        QueryMethod method,
        EquatableArray<SqlSegment> plainSegments,
        QuerySettings settings,
        List<DiagnosticInfo> problems
    )
    {
        if (!settings.CollectionMethod || method.Input is null)
        {
            return null;
        }

        var transaction = settings.Transaction;
        if (
            method.Engine == DatabaseEngine.PostgreSql
            && transaction is TransactionMode.ReadUncommitted or TransactionMode.Snapshot
        )
        {
            problems.Add(
                DiagnosticInfo.Create(
                    SqlDiagnostics.UnsupportedTransactionIsolation,
                    method.NameLocation,
                    method.QueryName,
                    transaction == TransactionMode.Snapshot ? "snapshot" : "read-uncommitted",
                    "PostgreSQL"
                )
            );
            return null;
        }

        return method with
        {
            Batch = new BatchCall(transaction),
            Collection =
                method.Collection == CollectionKind.IAsyncEnumerable ? CollectionKind.Array : method.Collection,
            Segments = method.Engine switch
            {
                DatabaseEngine.PostgreSql => plainSegments,
                DatabaseEngine.SqlServer => method.Segments,
                _ => throw UnexpectedEnumValueException.Of(method.Engine),
            },
        };
    }

    // Whether the query's input or output model, when it has one, is internal.  A model with no assignment is not: its
    // query has its own error already.
    private static bool HasInternalModel(QueryContext context, QueryModels models)
    {
        var (input, key, file, _, usable, _, _) = context;
        return (
                models.Input is not null
                && FindAssignment(input.Assignments, key, file.NormalizedPath, usable.QueryIndex, ModelRole.Input)
                    is { IsPublic: false }
            )
            || (
                models.Output is not null
                && FindAssignment(input.Assignments, key, file.NormalizedPath, usable.QueryIndex, ModelRole.Output)
                    is { IsPublic: false }
            );
    }

    // SQLSRC123 for a method that cannot take or return its internal models, at the marker that wrote its visibility,
    // else at its member location's, else at its name.  A nested class's visibility that another query wrote names the
    // first usable query of the class that writes one, as the placement takes it.  A repository query that writes none
    // has the repository's default, public, which the error names.  The default of any other location is never
    // refused, so a query that writes none is in such a class, and the null for one that is not is never given.
    private static DiagnosticInfo? ModelsNotFit(
        TargetType type,
        UsableQuery usable,
        UsableQuerySequence queries,
        string reason
    )
    {
        var (_, _, query, settings, placement) = usable;
        string source;
        LocationInfo location;
        if (settings.WrittenVisibility is { } written)
        {
            source = PlacementChecks.WrittenBy(PlaceText.Of(written.Place));
            location = query.VisibilityMarker ?? query.MemberLocationMarker ?? query.NameLocation;
        }
        else if (WriterOf(queries, placement.NestedClass) is { } writer)
        {
            source = PlacementChecks.WrittenBy(writer);
            location = query.MemberLocationMarker ?? query.NameLocation;
        }
        else if (settings.Output == OutputKind.Repository)
        {
            source = PlacementChecks.RepositoryDefault;
            location = query.MemberLocationMarker ?? query.NameLocation;
        }
        else
        {
            return null;
        }

        return DiagnosticInfo.Create(
            SqlDiagnostics.VisibilityNotFit,
            location,
            query.Name,
            PlacementChecks.NameOf(type),
            PlacementChecks.KeywordOf(placement.Visibility),
            source,
            PlacementChecks.TextOf(placement.Location),
            reason,
            PlacementChecks.VisibilityFixOf(settings.Output)
        );
    }

    // The place that wrote the nested class's visibility, with the query that wrote it: the first usable query of the
    // class that writes one, in their order, or null when none does.
    private static string? WriterOf(UsableQuerySequence queries, string? nestedClass)
    {
        foreach (var other in queries)
        {
            if (
                other.Placement.Location == MemberLocation.NestedClass
                && string.Equals(other.Placement.NestedClass, nestedClass, StringComparison.Ordinal)
                && other.Settings.WrittenVisibility is { } written
            )
            {
                return PlaceText.Of(written.Place) + " for the query '" + other.Query.Name + "'";
            }
        }

        return null;
    }

    // The ids of the warnings that a method gives: of each property type it reads or binds, which it names as its
    // model does, and of each converter it calls.
    private static List<string> WarningIdsOf(QueryModels models, MethodInput? input, MethodOutput? output)
    {
        var ids = new List<string>();
        AddTypes(models.Input);
        AddTypes(models.Output);
        foreach (var parameter in input?.Parameters ?? EquatableArray<MethodParameter>.Empty)
        {
            ids.AddRange(parameter.Write?.WarningIds ?? EquatableArray<string>.Empty);
        }

        foreach (var column in output?.Columns ?? EquatableArray<MethodColumn>.Empty)
        {
            ids.AddRange(column.Read?.WarningIds ?? EquatableArray<string>.Empty);
        }

        return ids;

        void AddTypes(EquatableArray<ModelProperty>? properties)
        {
            foreach (var property in properties ?? EquatableArray<ModelProperty>.Empty)
            {
                ids.AddRange(property.Type.WarningIds);
            }
        }
    }

    // SQLSRC275 for each token named as an argument that every method can have, as MethodArguments.IsReserved says, or,
    // for a repository's method, as the name the access of a source of its forms starts with, which the token's
    // argument would hide: once for each source that it hides.
    private static List<DiagnosticInfo> FindTokenProblems(SqlQuery query, List<MethodForm> forms)
    {
        var problems = new List<DiagnosticInfo>();
        foreach (var name in query.Tokens.Select(static token => token.Name))
        {
            if (MethodArguments.IsReserved(name))
            {
                problems.Add(
                    TokenProblem(
                        query,
                        name,
                        "an argument that a query method can have: connection, parameters, transaction, "
                            + "commandTimeout or cancellationToken"
                    )
                );
                continue;
            }

            for (var index = 0; index < forms.Count; index++)
            {
                var source = forms[index].Source;
                if (
                    !IsFirstOfItsSource(forms, index)
                    || MethodNameChecks.HiddenSourceReason(source, name) is not { } reason
                )
                {
                    continue;
                }

                problems.Add(TokenProblem(query, name, reason));
            }
        }

        return problems;
    }

    private static DiagnosticInfo TokenProblem(SqlQuery query, string name, string reason) =>
        DiagnosticInfo.Create(SqlDiagnostics.TokenNamedAsAnArgument, query.NameLocation, name, query.Name, reason);

    // Whether no form before the one of the index has its source, so that a source two forms share is checked once.
    private static bool IsFirstOfItsSource(List<MethodForm> forms, int index)
    {
        for (var before = 0; before < index; before++)
        {
            if (Equals(forms[before].Source, forms[index].Source))
            {
                return false;
            }
        }

        return true;
    }

    // The input model, or null when the query has no parameters.  False when it needs one and has none, when its
    // properties do not match its parameters, which is never thrown on, or when a parameter's converter blocks it.
    private static bool TryReadInput(
        QueryContext context,
        QueryModels models,
        Reading reading,
        out MethodInput? methodInput
    )
    {
        var (input, key, file, engine, usable, _, _) = context;
        var (_, queryIndex, query, _, _) = usable;
        methodInput = null;
        if (models.Input is not { } properties)
        {
            return true;
        }

        if (
            FindAssignment(input.Assignments, key, file.NormalizedPath, queryIndex, ModelRole.Input) is not { } model
            || properties.Count != query.Parameters.Count
        )
        {
            return false;
        }

        var parameters = ImmutableArray.CreateBuilder<MethodParameter>(properties.Count);
        var isBlocked = false;
        var lists = 0;
        for (var index = 0; index < properties.Count; index++)
        {
            var property = properties[index];
            var parameter = query.Parameters[index];
            var write = reading.ConversionOf(property, false, ref isBlocked);
            // A list's property is of its element, so its conversion is the element's.
            var prefix = parameter.IsList
                ? ListNames.PrefixOf(parameter, lists++, query.Parameters, query.DeclaredVariables, engine)
                : null;
            parameters.Add(
                new MethodParameter(
                    parameter.Name,
                    property.Name,
                    property.Type.Text,
                    property.Type.IsValueType,
                    property.IsNullable,
                    write,
                    models.ParameterTypes?[index],
                    property.Sequence,
                    parameter.HasNullTest,
                    prefix
                )
            );
        }

        methodInput = new MethodInput(
            model.TypeText,
            new EquatableArray<MethodParameter>(parameters.MoveToImmutable())
        );
        return !isBlocked;
    }

    // The output model, or null when the query's entry has no rows.  False when it needs one and has none, when its
    // columns' names do not match its properties, or when a column's converter blocks it.
    private static bool TryReadOutput(
        QueryContext context,
        QueryModels models,
        Reading reading,
        out MethodOutput? methodOutput
    )
    {
        var (input, key, file, _, usable, _, _) = context;
        var (_, queryIndex, _, settings, _) = usable;
        methodOutput = null;
        if (models.Output is not { } properties)
        {
            return true;
        }

        if (
            models.ColumnNames is not { } names
            || names.Count != properties.Count
            || FindAssignment(input.Assignments, key, file.NormalizedPath, queryIndex, ModelRole.Output)
                is not { } model
        )
        {
            return false;
        }

        var columns = ImmutableArray.CreateBuilder<MethodColumn>(properties.Count);
        var isBlocked = false;
        for (var index = 0; index < properties.Count; index++)
        {
            var property = properties[index];
            var read = reading.ConversionOf(property, true, ref isBlocked);
            columns.Add(
                new MethodColumn(
                    names[index],
                    property.Name,
                    property.Type.Text,
                    property.IsNullable,
                    read,
                    ThrowsOnJsonNull(property, read),
                    NullValueOf(property, read)
                )
            );
        }

        methodOutput = new MethodOutput(
            model.TypeText,
            model.Kind is ModelKind.Record or ModelKind.SealedRecord,
            new EquatableArray<MethodColumn>(columns.MoveToImmutable()),
            ConstructorOrder(properties, settings.Parameters.IsOn(GeneratorParameters.SortOutput))
        );
        return !isBlocked;
    }

    // The nulls of its own that the driver may give for the read: the property type's and the null of its text when it
    // is read as it is, and the converter's database side's when converted.  A read by element and the spatial read
    // have none.
    private static NullValues NullValueOf(ModelProperty property, Conversion? read) =>
        read switch
        {
            null => property.Type.NullValue | KnownNullValues.NullValuesOfText(property.Type.Text),
            { IsByElement: true } or { Kind: ConversionKind.Spatial } => NullValues.None,
            _ => KnownNullValues.NullValuesOfText(read.DatabaseText),
        };

    // Whether the read of a column into the property can give null for a JSON null, which a not-null property then
    // refuses: a node of System.Text.Json, whether a generated parse or the driver reads it, and the serializer's read
    // of the whole value.  An element read by element is checked by its conversion's MayReturnNull.
    private static bool ThrowsOnJsonNull(ModelProperty property, Conversion? read) =>
        !property.IsNullable
        && (
            JsonTypes.IsNode(ClrTypeName.KeywordTextOf(property.Type.Text))
            || read is { Kind: ConversionKind.Serializer, IsByElement: false, MayReturnNull: true }
        );

    // The ordinals in the order of the model's properties: by name, ordinally, when the model is sorted, as
    // TypeModels sorts it; the names are distinct ignoring case, so there are no ties.
    private static EquatableArray<int> ConstructorOrder(EquatableArray<ModelProperty> properties, bool isSorted)
    {
        var order = new int[properties.Count];
        for (var index = 0; index < order.Length; index++)
        {
            order[index] = index;
        }

        if (isSorted)
        {
            Array.Sort(order, (left, right) => string.CompareOrdinal(properties[left].Name, properties[right].Name));
        }

        return new EquatableArray<int>(ImmutableArray.Create(order));
    }

    // The type's assignment of the query and role, by a search of the type's run.
    private static ModelAssignment? FindAssignment(
        EquatableArray<ModelAssignment> assignments,
        string key,
        string path,
        int queryIndex,
        ModelRole role
    )
    {
        var at = ModelAssignment.IndexOf(assignments, key, path, queryIndex, role);
        return at >= 0 ? assignments[at] : null;
    }

    // The planned queries in order: the problems of each, then SQLSRC274 at each of its methods whose name two or more
    // queries' methods have, which leaves it none, or else its methods when their driver allows them, with the ids of
    // their warnings and the libraries whose conversions they call.
    private static void AddPlanned(
        List<Planned> planned,
        ImmutableArray<QueryMethod>.Builder methods,
        ImmutableArray<DiagnosticInfo>.Builder diagnostics,
        SortedSet<string> warningIds,
        ref SortedSet<SqlLibrary>? conversionLibraries
    )
    {
        // By the class that holds each method and its name: two classes may each have a method of one name.
        var byName = new Dictionary<(MemberLocation, string?, string), List<string>>();
        foreach (var plan in planned)
        {
            // An index, not a Select of the names, which would allocate for each query.
            for (var index = 0; index < plan.Methods.Length; index++)
            {
                var method = plan.Methods[index];
                // A collection method that shares the name of a method of its query by design, which is no clash of the
                // query with itself, clashes where that method does.  A stream's synchronous one shares none.
                if (SharesAMethodsName(plan, method))
                {
                    continue;
                }

                if (!byName.TryGetValue(KeyOf(method), out var queries))
                {
                    queries = [];
                    byName.Add(KeyOf(method), queries);
                }

                queries.Add(plan.QueryName);
            }
        }

        foreach (var plan in planned)
        {
            diagnostics.AddRange(plan.Problems);
            var clashes = false;
            foreach (var method in plan.Methods)
            {
                if (!SharesAMethodsName(plan, method) && byName[KeyOf(method)] is { Count: > 1 } queries)
                {
                    var other = queries[0] == plan.QueryName ? queries[1] : queries[0];
                    diagnostics.Add(
                        DiagnosticInfo.Create(
                            SqlDiagnostics.MethodNameTaken,
                            plan.NameLocation,
                            plan.QueryName,
                            method.Name,
                            "the method of the query '" + other + "' has that name too"
                        )
                    );
                    clashes = true;
                }
            }

            if (clashes || !plan.IsDriverUsable)
            {
                continue;
            }

            foreach (var method in plan.Methods)
            {
                methods.Add(method);
                MethodLibraries.AddConversionLibraries(method, ref conversionLibraries);
            }

            if (plan.Methods.Length > 0)
            {
                warningIds.UnionWith(plan.WarningIds);
            }
        }
    }

    // Whether the method is a collection method with the name and class of a method of its query that is not one.
    private static bool SharesAMethodsName(Planned plan, QueryMethod method)
    {
        if (method.Batch is null)
        {
            return false;
        }

        // An index, not Any, which would allocate a closure for each method.
        for (var index = 0; index < plan.Methods.Length; index++)
        {
            if (plan.Methods[index].Batch is null && KeyOf(plan.Methods[index]) == KeyOf(method))
            {
                return true;
            }
        }

        return false;
    }

    // The class that holds the method, and its name.
    private static (MemberLocation, string?, string) KeyOf(QueryMethod method) =>
        (method.Host.Location, method.Host.NestedClass, method.Name);

    // The shape as the name marker writes it.
    private static string ShapeName(ResultShape shape) =>
        shape switch
        {
            ResultShape.One => "one",
            ResultShape.OneOptional => "one-optional",
            ResultShape.Many => "many",
            ResultShape.None => "none",
            ResultShape.RowCount => "rowcount",
            _ => throw UnexpectedEnumValueException.Of(shape),
        };

    // The values that planning one query reads from its type and its file: the type's input and key, the query's file
    // and the engine of its dialect, the query with its place and settings, for a repository query whose database has
    // one, its connection, and the name of the type's interface, when it gets one.
    private readonly record struct QueryContext(
        MethodsInput Input,
        string Key,
        ParsedSqlFile File,
        DatabaseEngine Engine,
        UsableQuery Query,
        ResolvedConnection? Connection,
        string? InterfaceName
    );

    // What deciding the converters of one query's properties reads: whether its driver allows a method, without which
    // nothing is decided, and the context of its conversions.
    private readonly record struct Reading(bool IsDriverUsable, ConversionContext Conversions)
    {
        // The property's conversion, null with nothing decided when the driver allows no method.  A block is OR-ed in.
        public Conversion? ConversionOf(ModelProperty property, bool isRead, ref bool isBlocked)
        {
            if (!IsDriverUsable)
            {
                return null;
            }

            var conversion = ConversionPlanner.Plan(
                property.Type,
                isRead,
                property.Subject,
                Conversions,
                out var blocked
            );
            isBlocked |= blocked;
            return conversion;
        }
    }

    // The converters of the type's slice that serve each target, filtered once for the type, and only for a target that
    // one of its queries is on: at most three lists, never one for each query.  A slice without a library's edge is
    // every target's as it is, so a type without one allocates nothing.
    private struct ServedConverters(EquatableArray<Converter> all)
    {
        private readonly bool _hasLibraryEdge = HasLibraryEdge(all);

        private EquatableArray<Converter>? _sqlServer;

        private EquatableArray<Converter>? _npgsqlBefore10;

        private EquatableArray<Converter>? _npgsql10;

        // The converters that serve the target, in the order of the slice.
        public EquatableArray<Converter> Of(ConverterTargets target)
        {
            if (!_hasLibraryEdge)
            {
                return all;
            }

            if (target == ConverterTargets.SqlServer)
            {
                return _sqlServer ??= Serving(all, target);
            }

            return target == ConverterTargets.NpgsqlBefore10
                ? _npgsqlBefore10 ??= Serving(all, target)
                : _npgsql10 ??= Serving(all, target);
        }

        // By index, so that the search boxes no enumerator.
        private static bool HasLibraryEdge(EquatableArray<Converter> converters)
        {
            for (var index = 0; index < converters.Count; index++)
            {
                if (converters[index].Library is not null)
                {
                    return true;
                }
            }

            return false;
        }

        // The converters that serve the target, or the slice itself when every one does.
        private static EquatableArray<Converter> Serving(EquatableArray<Converter> converters, ConverterTargets target)
        {
            var serving = ImmutableArray.CreateBuilder<Converter>(converters.Count);
            serving.AddRange(converters.Where(converter => converter.Serves(target)));

            return serving.Count == converters.Count
                ? converters
                : new EquatableArray<Converter>(serving.ToImmutable());
        }
    }

    // One query's problems and its methods, none when it cannot have one, with whether its driver allows them and the
    // ids of the warnings they give.
    private sealed record Planned(
        List<DiagnosticInfo> Problems,
        string QueryName,
        LocationInfo NameLocation,
        ImmutableArray<QueryMethod> Methods,
        bool IsDriverUsable,
        List<string> WarningIds
    );
}
