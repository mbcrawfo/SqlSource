using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using SqlSource.Generation.Emitting.QueryMethods.Lists;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Repositories;

namespace SqlSource.Generation.Emitting.QueryMethods;

/// <summary>
/// Writes the body of a query's method that runs its command, the phase of <see cref="QueryMethodWriter" /> after
/// <see cref="HeaderWriter" />: the refusal of a completed transaction, the SQL, for a repository's method the
/// connection from its source, the opening of a closed connection, the command and the binding of its parameters, and
/// the closing of the connection in a <c>finally</c>.  Under <see cref="QueryMethod.RequiresOpenConnection" /> the
/// refusal of a connection that is not open takes the place of the opening and the closing.
/// <see cref="RowsWriter" /> writes the execution.
/// </summary>
internal static class CommandWriter
{
    // The lines around the assignment of a command's SQL when its tokens or its lists build it.
    private const string SqlFromTokensStart =
        "#pragma warning disable CA2100 // The text of a token is the caller's own choice.\n";

    private const string SqlFromListsStart =
        "#pragma warning disable CA2100 // The text is the query's own, with a parameter for each value of a list.\n";

    private const string SqlFromTokensEnd = "#pragma warning restore CA2100\n";

    // The refusal of a completed transaction when the capabilities have it, then the SQL, the opening of a closed
    // connection, the command, its parameters and its execution, and the closing of the connection in a finally, at
    // the indent of the method's body.  A method that requires an open connection refuses another one first, before
    // the transaction that a connection completes when it closes, and neither opens nor closes it.  A repository's
    // method refuses it once it has it from its source, inside the scope that disposes a factory's.
    internal static void AppendBody(in QueryMethodContext context, string indent)
    {
        var requiresOpen = context.Method.RequiresOpenConnection;
        if (requiresOpen && context.Arguments.TakesConnection)
        {
            AppendConnectionCheck(in context, indent);
        }

        if (context.Capabilities.Has(ExecutionCapabilities.RefusesCompletedTransaction))
        {
            ExecutionCapabilityWriter.AppendCompletedTransactionCheck(in context, indent);
        }

        AppendSql(in context, indent);
        if (requiresOpen)
        {
            if (context.Method.Source is { } source)
            {
                AppendAcquire(in context, source, indent);
                AppendConnectionCheck(in context, indent);
            }

            AppendCommand(in context, indent);
            AppendBindings(in context, indent);
            RowsWriter.AppendExecution(in context, indent);
            return;
        }

        var blockIndent = GeneratedText.Deeper(indent);
        AppendOpen(in context, indent);
        AppendCommand(in context, blockIndent);
        AppendBindings(in context, blockIndent);
        RowsWriter.AppendExecution(in context, blockIndent);
        AppendClose(in context, indent);
    }

    // The refusal of a connection that is not open, then a blank line.  Only the flag Open is tested, since a driver or
    // a wrapper of one may add Executing or Fetching to it.
    internal static void AppendConnectionCheck(in QueryMethodContext context, string indent)
    {
        var builder = context.Builder;
        var connection = context.Locals.Connection;
        QueryMethodWriter.AppendIf(
            builder,
            indent,
            "(" + connection + ".State & global::System.Data.ConnectionState.Open) == 0"
        );
        _ = builder
            .Append(indent)
            .Append(GeneratedText.Indent)
            .Append("throw new global::System.InvalidOperationException(")
            .Append(
                SymbolDisplay.FormatLiteral(
                    "The connection given to the query '" + context.Method.QueryName + "' is not open; its state is ",
                    quote: true
                )
            )
            .Append(" + ")
            .Append(connection)
            .Append(".State + \".\");\n");
        QueryMethodWriter.AppendEnd(builder, indent);
        _ = builder.Append('\n');
    }

    // For a repository's method the connection from its source, then the opening of a closed connection and the start
    // of the try whose finally, AppendClose's, closes it again, at the indent of the method's body.  A collection
    // method opens and closes its connection as a query method does.
    internal static void AppendOpen(in QueryMethodContext context, string indent)
    {
        var builder = context.Builder;
        var locals = context.Locals;
        var spelling = context.Spelling;
        if (context.Method.Source is { } source)
        {
            AppendAcquire(in context, source, indent);
        }

        _ = builder
            .Append(indent)
            .Append("var ")
            .Append(locals.WasClosed)
            .Append(" = ")
            .Append(locals.Connection)
            .Append(".State == global::System.Data.ConnectionState.Closed;\n");
        QueryMethodWriter.AppendIf(builder, indent, locals.WasClosed);
        _ = builder.Append(GeneratedText.Deeper(indent));
        _ = spelling.AppendCallStart(builder, locals.Connection, DriverCall.Open);
        _ = spelling.AppendToken(builder, MethodArguments.CancellationToken, afterArgument: false);
        _ = spelling.AppendCallEnd(builder).Append(";\n");
        QueryMethodWriter.AppendEnd(builder, indent);
        _ = builder.Append('\n');
        AppendTry(builder, indent);
    }

    // The start of the try that AppendClose ends.
    internal static void AppendTry(StringBuilder builder, string indent) =>
        _ = builder.Append(indent).Append("try\n").Append(indent).Append("{\n");

    // The end of AppendTry's try, and its finally, which closes the connection when the method opened it, after a
    // collection method that restores the session's isolation level has restored it.  A collection method that requires
    // an open connection has the try for the restore alone.
    internal static void AppendClose(in QueryMethodContext context, string indent)
    {
        var builder = context.Builder;
        var locals = context.Locals;
        var blockIndent = GeneratedText.Deeper(indent);
        _ = builder.Append(indent).Append("}\n").Append(indent).Append("finally\n").Append(indent).Append("{\n");
        var restoresIsolation = context.Capabilities.Has(ExecutionCapabilities.RestoresSessionIsolation);
        if (restoresIsolation)
        {
            ExecutionCapabilityWriter.AppendIsolationLevelRestore(in context, blockIndent);
        }

        if (!context.Method.RequiresOpenConnection)
        {
            if (restoresIsolation)
            {
                _ = builder.Append('\n');
            }

            QueryMethodWriter.AppendIf(builder, blockIndent, locals.WasClosed);
            _ = builder.Append(blockIndent).Append(GeneratedText.Indent);
            _ = context.Spelling.AppendCallStart(builder, locals.Connection, DriverCall.Close);
            _ = context.Spelling.AppendCallEnd(builder).Append(";\n");
            QueryMethodWriter.AppendEnd(builder, blockIndent);
        }

        QueryMethodWriter.AppendEnd(builder, indent);
    }

    // The SQL the constant would have held, or, with tokens, the string the token method would have returned, built
    // by the same code, which with lists writes each use of a list as the list's values.  A collection method writes it
    // once, or for each item when its lists make each item's SQL its own.
    internal static void AppendSql(in QueryMethodContext context, string indent)
    {
        var builder = context.Builder;
        var segments = context.Method.Segments;
        var locals = context.Locals;
        if (context.Tokens.Count == 0 && locals.Lists is null)
        {
            _ = builder
                .Append(indent)
                .Append("const string ")
                .Append(locals.Sql)
                .Append(" = ")
                .Append(SymbolDisplay.FormatLiteral(MethodWriter.GetSql(segments), quote: true))
                .Append(";\n");
            return;
        }

        _ = builder.Append(indent).Append("var ").Append(locals.Sql).Append(" = ");
        MethodWriter.AppendCreate(
            builder,
            GeneratedText.Deeper(indent),
            indent,
            segments,
            context.Tokens,
            context.SpelledTokens,
            locals.Span,
            locals.State,
            locals.Lists
        );
        _ = builder.Append(";\n");
    }

    // The command, disposed when the method ends, its SQL, and for a method that takes its connection its transaction
    // and its timeout.
    private static void AppendCommand(in QueryMethodContext context, string indent)
    {
        var builder = context.Builder;
        var locals = context.Locals;
        _ = builder
            .Append(indent)
            .Append("var ")
            .Append(locals.Command)
            .Append(" = ")
            .Append(locals.Connection)
            .Append(".CreateCommand();\n");
        _ = context.Spelling.AppendUsing(builder, indent, locals.CommandScope, locals.Command);
        AppendCommandText(in context, indent);
        // A repository's method takes neither a transaction nor a timeout, and leaves the command's own.
        if (context.Arguments.TakesConnection)
        {
            _ = builder
                .Append(indent)
                .Append(locals.Command)
                .Append(".Transaction = ")
                .Append(locals.Transaction)
                .Append(";\n");
            QueryMethodWriter.AppendIf(builder, indent, MethodArguments.CommandTimeout + ".HasValue");
            _ = builder
                .Append(indent)
                .Append(GeneratedText.Indent)
                .Append(locals.Command)
                .Append(".CommandTimeout = ")
                .Append(MethodArguments.CommandTimeout)
                .Append(".Value;\n");
            QueryMethodWriter.AppendEnd(builder, indent);
        }

        _ = builder.Append('\n');
    }

    // The assignment of the SQL to the command, a query method's or a collection method's batch command.  A command
    // whose SQL is built at run time, from the text of its tokens or for the values of its lists, is what CA2100 flags,
    // and its tokens are text that the caller chooses, and its lists' uses the query's own text, so the assignment
    // turns the rule off around itself and nothing else.
    internal static void AppendCommandText(in QueryMethodContext context, string indent)
    {
        var locals = context.Locals;
        var builtAtRunTime = context.Tokens.Count > 0 || locals.Lists is not null;
        var start = context.Tokens.Count > 0 ? SqlFromTokensStart : SqlFromListsStart;
        _ = context
            .Builder.Append(builtAtRunTime ? indent + start : string.Empty)
            .Append(indent)
            .Append(locals.Command)
            .Append(".CommandText = ")
            .Append(locals.Sql)
            .Append(";\n")
            .Append(builtAtRunTime ? indent + SqlFromTokensEnd : string.Empty);
    }

    // The statements that get a repository's method its connection from its source, into the connection's local: a
    // new connection of the engine's driver from a connection string, one opened from a data source, or the one a
    // factory returns, each disposed when the method ends, as the command and the reader are, or a borrowed one, which
    // is not.  A source that is null, or the holder of a held one, throws.
    internal static void AppendAcquire(in QueryMethodContext context, ConnectionSource source, string indent)
    {
        var builder = context.Builder;
        var locals = context.Locals;
        var spelling = context.Spelling;
        _ = builder.Append(indent).Append("var ").Append(locals.Connection).Append(" = ");
        switch (source.Kind)
        {
            case ConnectionSourceKind.ConnectionString:
                _ = builder.Append("new ").Append(context.Method.Engine.ConnectionTypeText()).Append('(');
                AppendSourceOrThrow(builder, spelling, source, locals);
                _ = builder.Append(')');
                break;
            case ConnectionSourceKind.DataSource:
                // The data source, or its throw, is the call's target, in parentheses.
                _ = spelling.AppendAwait(builder).Append('(');
                AppendSourceOrThrow(builder, spelling, source, locals);
                _ = spelling.AppendCallMember(builder.Append(')'), DriverCall.OpenConnection);
                _ = spelling.AppendToken(builder, MethodArguments.CancellationToken, afterArgument: false);
                _ = spelling.AppendCallEnd(builder);
                break;
            case ConnectionSourceKind.Factory:
            case ConnectionSourceKind.Borrowed:
                AppendSourceOrThrow(builder, spelling, source, locals);
                break;
            default:
                throw UnexpectedEnumValueException.Of(source.Kind);
        }

        _ = builder.Append(";\n");
        if (locals.ConnectionScope.Length > 0)
        {
            _ = spelling.AppendUsing(builder, indent, locals.ConnectionScope, locals.Connection);
        }
    }

    // The source's value, or the exception that says it is null: its member, as the method reaches it, read, or called
    // with the token when it takes one, the method's or default, and awaited when it is an asynchronous factory.  The
    // holder that the access starts with, when the locals give one to check, is checked first, in parentheses, and the
    // member is read from what the check gives, cast to the interface when the source has one to cast it to.
    // MemberHiding models this read or call: no argument, or one CancellationToken, the method's or a default of its
    // type.  An untyped default would bind to other overloads, so a change to these arguments changes MemberHiding too.
    private static void AppendSourceOrThrow(
        StringBuilder builder,
        CallSpelling spelling,
        ConnectionSource source,
        QueryMethodLocals locals
    )
    {
        var access = locals.SourceAccess;
        var holder = locals.SourceHolder;
        var isAwaited = source is { Kind: ConnectionSourceKind.Factory, IsAsync: true };
        if (isAwaited)
        {
            _ = spelling.AppendAwait(builder);
        }

        if (holder.Length > 0)
        {
            var cast = source.HolderCastText;
            _ = builder.Append('(');
            if (cast is not null)
            {
                _ = builder.Append('(').Append(cast).Append(")(");
            }

            _ = builder.Append(holder);
            AppendThrowIfNull(builder, locals.SourceHolderName, source.TypeName);
            _ = builder.Append(cast is null ? ")" : "))").Append(access, holder.Length, access.Length - holder.Length);
        }
        else
        {
            _ = builder.Append(access);
        }

        if (source.Member == CandidateMember.Method)
        {
            _ = builder.Append('(');
            if (source.TakesCancellationToken)
            {
                _ = spelling.AppendSourceToken(builder, MethodArguments.CancellationToken);
            }

            _ = isAwaited ? spelling.AppendCallEnd(builder) : builder.Append(')');
        }

        AppendThrowIfNull(builder, source.MemberName, source.TypeName);
    }

    // The ?? and the exception it throws, which says that the source, or the holder of a held one, of the name is null.
    internal static void AppendThrowIfNull(StringBuilder builder, string name, string typeName) =>
        _ = builder
            .Append(" ?? throw new global::System.InvalidOperationException(")
            .Append(
                SymbolDisplay.FormatLiteral(
                    "The connection source '" + name + "' of '" + typeName + "' is null.",
                    quote: true
                )
            )
            .Append(')');

    // Each parameter of the input, in a block of its own, bound by the binder of the method's engine into the command,
    // a query method's or a collection method's batch command, from the input, the argument or the item.  A list binds
    // each of its values, and its null test.
    internal static void AppendBindings(in QueryMethodContext context, string indent)
    {
        var builder = context.Builder;
        var locals = context.Locals;
        if (context.Method.Input is { } input)
        {
            var binder = ParameterBinder.For(context.Method.Engine);
            var bindingContext = new BindingContext(
                builder,
                GeneratedText.Deeper(indent),
                locals.Command,
                locals.Parameter,
                locals.Input,
                locals.ConversionNames
            );
            var list = 0;
            foreach (var parameter in input.Parameters)
            {
                if (parameter.IsList)
                {
                    ListBindingWriter.AppendBindings(
                        in context,
                        binder,
                        bindingContext,
                        locals.Lists!.Each[list++],
                        indent
                    );
                }
                else
                {
                    _ = builder.Append(indent).Append("{\n");
                    binder.Append(bindingContext, parameter);
                    QueryMethodWriter.AppendEnd(builder, indent);
                }

                _ = builder.Append('\n');
            }
        }
    }
}
