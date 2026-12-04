using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SqlSource.Generation.Emitting.QueryMethods.CollectionMethods;
using SqlSource.Generation.Emitting.QueryMethods.Lists;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Repositories;
using SqlSource.Generation.Types;

namespace SqlSource.Generation.Emitting.QueryMethods;

/// <summary>
/// The names of the locals of a query's method and of its lambdas' parameters, none of which an argument has, and of
/// the connection and the transaction the method runs its query on: the arguments' own, or, for a repository's method,
/// a local of the connection, which the name its source's access starts with does not take either, and no transaction.
/// The locals that read rows are named only for a method that reads them, whose output is given, the value of a
/// converted parameter, or of an array its property holds as any sequence, only for a method that has one, the element
/// of an array and its value only for a method that converts one by element, the iterator only for a method that
/// streams, the flag of a row being yielded only for one whose <see cref="ExecutionCapabilities" /> drain when its loop
/// is left at a row, the exception its catch takes only for one whose capabilities check for a rollback at its read or
/// after a database error, the flag of a later error only for one whose capabilities check after a database error, the
/// result of a read only for one of those that streams, the names of its lists only for a method that has one, and the
/// item and the names of its batches only for a collection method.
/// </summary>
internal sealed class QueryMethodLocals
{
    // How the access of an instance member starts.
    private const string This = "this.";

    /// <summary>
    /// Takes the name of each local the method declares, for what it has.
    /// </summary>
    /// <param name="arguments">The method's arguments, whose names no local takes.</param>
    /// <param name="input">The input model, or null when the query has no parameters.</param>
    /// <param name="output">The output model of a method that reads rows, or null.</param>
    /// <param name="streams">Whether the method streams its rows.</param>
    /// <param name="capabilities">What the engine needs of the method beyond its command and its rows.</param>
    /// <param name="source">The member that gives a repository's method its connection, or null.</param>
    /// <param name="givenNulls">
    /// The nulls the engine's driver gives for a <c>NULL</c> instead of throwing, which a not-null column that reads
    /// one of them is read into a local to refuse.
    /// </param>
    /// <param name="takesItems">
    /// Whether the method is a collection method, which reads its parameters from each item.  A flag, as
    /// <paramref name="streams" /> is, since the locals are built from values and not from the method.
    /// </param>
    public QueryMethodLocals(
        MethodArguments arguments,
        MethodInput? input,
        MethodOutput? output,
        bool streams,
        ExecutionCapabilities capabilities,
        ConnectionSource? source,
        NullValues givenNulls,
        bool takesItems = false
    )
    {
        var names = new LocalNames(Seed(arguments, source));
        Input = takesItems ? names.Take("item") : MethodArguments.Parameters;
        if (arguments.TakesConnection)
        {
            Connection = MethodArguments.Connection;
            Transaction = MethodArguments.Transaction;
        }
        else
        {
            Connection = names.Take("connection");
            Transaction = string.Empty;
        }

        ConnectionScope = source is null or { Kind: ConnectionSourceKind.Borrowed }
            ? string.Empty
            : names.Take("connectionScope");
        (SourceLocal, SourceValue, SourceAccess, SourceHolder, SourceHolderName) = SourceOf(source, streams, names);

        Sql = names.Take("sql");
        WasClosed = names.Take("wasClosed");
        Command = names.Take("command");
        CommandScope = names.Take("commandScope");
        Parameter = names.Take("parameter");
        var byElement = HasByElement(input, output);
        ConversionNames = new ConversionNames(
            MatchesAValue(input) ? names.Take("value") : string.Empty,
            byElement ? names.Take("element") : string.Empty,
            byElement ? names.Take("item") : string.Empty
        );
        GivenNulls = givenNulls;
        if (output is null)
        {
            Reader = ReaderScope = Rows = Row = string.Empty;
            Values = [];
        }
        else
        {
            Reader = names.Take("reader");
            ReaderScope = names.Take("readerScope");
            Rows = names.Take("rows");
            Row = names.Take("row");
            Values = new string?[output.Columns.Count];
            for (var index = 0; index < output.Columns.Count; index++)
            {
                var column = output.Columns[index];
                if (!column.IsNullable && (column.NullValue & givenNulls) != NullValues.None)
                {
                    Values[index] = names.Take("value" + index.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        Span = names.Take("span");
        State = names.Take("state");
        Iterator = streams ? names.Take("ReadRows") : string.Empty;
        AtRow = capabilities.Has(ExecutionCapabilities.DrainsWhenLeftAtARow) ? names.Take("atRow") : string.Empty;
        Exception =
            capabilities.Has(ExecutionCapabilities.ChecksRollbackAtRead)
            || capabilities.Has(ExecutionCapabilities.ChecksRollbackAfterDatabaseError)
                ? names.Take("exception")
                : string.Empty;
        RaisedLater = capabilities.Has(ExecutionCapabilities.ChecksRollbackAfterDatabaseError)
            ? names.Take("raisedLater")
            : string.Empty;
        HasRow =
            streams && capabilities.Has(ExecutionCapabilities.ChecksRollbackAfterDatabaseError)
                ? names.Take("hasRow")
                : string.Empty;
        Lists = ListLocals.Of(input, names);
        Batch = BatchLocals.Of(takesItems, names, capabilities);
    }

    // What the bindings and the lists read the query's parameters from: the argument for a query method, and for a
    // collection method the local that holds the item being run, whose name no argument or other local has.
    public string Input { get; }

    // The connection the body runs the query on: the argument, or the local a repository's method gets it into from its
    // source (docs/architecture/generator.md, "Adding a kind of method").
    public string Connection { get; }

    // The transaction the body runs the query in: the argument, or empty for a repository's method, which takes none.
    public string Transaction { get; }

    // The scope that disposes the connection a repository's method made, or empty when it borrows one or takes it.
    public string ConnectionScope { get; }

    // The local that a struct repository's streaming method declares before its iterator, since a local function of a
    // struct reaches neither this nor a primary-constructor parameter: the holder of a held source, the source's value,
    // or a copy of the struct for an instance method, through which overloads resolve as written.  Empty, as
    // SourceValue is, for any other method.
    public string SourceLocal { get; }

    // What SourceLocal is set to: the holder's access, which the declaration checks for null when SourceHolderName is
    // set, the source's access, or this.
    public string SourceValue { get; }

    // The source as the body reaches it: its access, or through SourceLocal.  A held source whose member the holder's
    // class cannot be called by reaches it through the holder, or SourceLocal, cast to the interface, unless the body
    // checks the holder, whose check the cast then wraps.  Empty for a method that takes its connection.
    public string SourceAccess { get; }

    // The start of SourceAccess that the body checks for null before it reads the member after it: a held source's
    // holder.  Empty for a source that is not held, for one whose holder cannot be null, and for one whose holder
    // SourceLocal holds, checked where it is declared.
    public string SourceHolder { get; }

    // The name of the holder that the method checks for null, as its exception gives it: the holder that SourceHolder
    // reaches in the body, or the one SourceLocal's declaration reads.  Empty when the method checks no holder: the
    // source is not held, or its holder cannot be null.
    public string SourceHolderName { get; }

    public string Sql { get; }

    public string WasClosed { get; }

    public string Command { get; }

    public string CommandScope { get; }

    public string Parameter { get; }

    // The pattern variable that holds the value of a converted parameter, or of an array that its property holds as
    // any sequence, in its binding, which is a block of its own, so that one name serves every parameter; and the
    // parameter of the static lambda that converts an array's element, and the element that is not null, which no
    // other lambda's parameter has.
    public ConversionNames ConversionNames { get; }

    public string Reader { get; }

    public string ReaderScope { get; }

    public string Rows { get; }

    public string Row { get; }

    // For each column, the local its value is read into before the row, or null when the row reads it.
    public string?[] Values { get; }

    // The nulls of its own that the engine's driver gives for a NULL in place of a throw, which a column's local is
    // checked for.
    public NullValues GivenNulls { get; }

    public string Span { get; }

    public string State { get; }

    // The local function a streaming method returns, which reads its rows.
    public string Iterator { get; }

    // The flag that is true while the iterator is suspended at the yield of a row.
    public string AtRow { get; }

    // The exception that the catch of a method that checks for a rollback takes.
    public string Exception { get; }

    // The flag that is true when the rest of the batch, read after a database error, raised an error of its own.
    public string RaisedLater { get; }

    // The result of a streamed read, which the read assigns in a try of its own, as the loop cannot read in its
    // condition when a catch is to follow the read.
    public string HasRow { get; }

    // The names of what the method declares for its lists, or null when it has none.
    public ListLocals? Lists { get; }

    // The names of what a collection method declares to run its items in batches, or null for a query method.
    public BatchLocals? Batch { get; }

    // The local of a struct repository's streaming method, its value, the source as the body reaches it, the holder the
    // body checks, and the name of the holder that is checked, in the body or where the local is declared.  A held
    // source's holder is copied, so that its check runs before the iterator, and its member is reached through the
    // copy.  A holder that cannot be null is not checked.  A static method is reached through its type, which the
    // iterator can reach.
    private static (string Local, string Value, string Access, string Holder, string HolderName) SourceOf(
        ConnectionSource? source,
        bool streams,
        LocalNames names
    )
    {
        var empty = string.Empty;
        if (source is null)
        {
            return (empty, empty, empty, empty, empty);
        }

        var checkedName = source is { HolderName: { } name, HolderCanBeNull: true } ? name : empty;
        if (!streams || !source.InStruct)
        {
            if (checkedName.Length > 0 && source.HolderAccessText is { } checkedHolder)
            {
                return (empty, empty, source.AccessText, checkedHolder, checkedName);
            }

            var access = source.HolderAccessText is { } uncheckedHolder
                ? CastOf(source, uncheckedHolder) + source.AccessText.Substring(uncheckedHolder.Length)
                : source.AccessText;
            return (empty, empty, access, empty, empty);
        }

        if (source.HolderAccessText is { } holder)
        {
            var local = names.Take("source");
            return (
                local,
                holder,
                CastOf(source, local) + source.AccessText.Substring(holder.Length),
                empty,
                checkedName
            );
        }

        if (source.Member != CandidateMember.Method)
        {
            var local = names.Take("source");
            return (local, source.AccessText, local, empty, empty);
        }

        // An instance member's access is this, a dot and its name; a static one's starts with its type.
        if (!source.AccessText.StartsWith(This, StringComparison.Ordinal))
        {
            return (empty, empty, source.AccessText, empty, empty);
        }

        var self = names.Take("self");
        return (self, "this", self + source.AccessText.Substring(This.Length - 1), empty, empty);
    }

    // The holder, or the local that holds it, cast to the interface in parentheses when the source has one to cast it
    // to, else as it is.
    private static string CastOf(ConnectionSource source, string holder) =>
        source.HolderCastText is { } cast ? "((" + cast + ")" + holder + ")" : holder;

    // Whether a parameter's binding matches its value as one that can be null: one bound through a converter, or an
    // array that its property holds as any sequence.
    private static bool MatchesAValue(MethodInput? input) =>
        input is not null
        && input.Parameters.Any(static parameter => parameter.Write is not null || parameter.IsArraySequence);

    private static bool HasByElement(MethodInput? input, MethodOutput? output) =>
        (input is not null && input.Parameters.Any(static parameter => parameter.Write is { IsByElement: true }))
        || (output is not null && output.Columns.Any(static column => column.Read is { IsByElement: true }));

    // The names of the method's arguments, and the name its source's access starts with, which no local may take.
    private static IEnumerable<string> Seed(MethodArguments arguments, ConnectionSource? source)
    {
        foreach (var argument in arguments)
        {
            yield return argument.Name;
        }

        if (source?.LeadingName is { } leadingName)
        {
            yield return leadingName;
        }
    }
}
