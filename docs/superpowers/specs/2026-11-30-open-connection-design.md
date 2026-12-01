# The generator parameter `open-connection`

## Intent

A generated method opens a closed connection and closes it again.  A user who wants the calling code to own the connection's lifetime has no way to say so, and a forgotten open goes unnoticed.  `open-connection=off` makes a query's methods throw instead.

## Goals

- A switch, `open-connection`, with the values `on` and `off` as every switch has.  `on` is the default, and generates exactly what is generated without the parameter.
- Under `off`, a method throws `InvalidOperationException` when a connection that the user's code supplies is not open.

## Non-goals

- A custom exception type.
- A change to what a method does under `on`, or with a connection that the method makes itself.
- A new diagnostic.

## Anti-goals

- A missing open that shows only sometimes, or that is reported as another mistake.

## Behavior under `off`

Decided by the owner:

| Where the connection comes from | Under `off` |
|----|----|
| The argument of a `methods` query | Throws when it is not open |
| A repository's borrowed connection: a marked field, property or parameter | Throws when it is not open |
| A repository's marked method, which hands over a connection | Throws when it is not open, and disposes the connection as it does now |

Proposed in the conversation, and not objected to:

- **A connection string or a data source changes nothing.**  The method makes that connection itself, so no calling code could have opened it.
- **Not open means that `State` lacks the flag `ConnectionState.Open`.**  `Closed`, `Connecting` and `Broken` throw.  Testing the flag, and not equality, accepts a driver or a wrapper that adds `Executing` or `Fetching`.
- **Every method of the query follows it**: its query method and its collection method, asynchronous, synchronous and streaming.
- **The message names the query and the state**: "The connection given to the query 'GetUser' is not open; its state is Closed."
- **The check runs before SQL Server's refusal of a completed transaction.**  Closing a connection ends its transaction, so the other order would blame the transaction.
- **A streaming method throws when its loop starts**, where it opens the connection under `on`, and where the refusal of a completed transaction runs.
- **A collection method checks before it returns for an empty collection**, as it does for a completed transaction.  With a marked method it does not: an empty collection returns without calling the marked method, as it does now, since a check would open a connection only to inspect it.
- **The method never opens the connection.**  It closes nothing either, apart from disposing the connection of a marked method.

## Approaches

- **A. An inline check in each method (picked by the owner).**  The message names the query and is the same on both drivers, the check runs before the refusal of a completed transaction, and an empty collection is checked.  It costs a few generated lines, and saves the open, the `try` and the close.
- **B. Emit nothing and let the driver throw.**  Npgsql 10.0.3 and Microsoft.Data.SqlClient 7.0.2 both throw `InvalidOperationException` for a command, a batch and `BeginTransactionAsync` on a closed connection.  But the messages differ and name no query, an empty collection passes, and on SQL Server a transaction whose connection was closed is reported as completed.
- **C. A shared helper class, one per project (dropped).**  It saves a few lines in each method, and adds a type of which projects that share internals must each keep a copy.

A custom exception was dropped too.  Nobody needs to catch the caller's mistake by type, and a fourth exception would change the set that `ExceptionProbe` requires, so a project could not share the exceptions of one on an older SqlSource.

## Generated code

For a `methods` query, in place of `wasClosed`, the open, the `try` and the `finally`:

```csharp
if ((connection.State & global::System.Data.ConnectionState.Open) == 0)
{
    throw new global::System.InvalidOperationException(
        $"The connection given to the query 'GetUser' is not open; its state is {connection.State}.");
}
```

- The check replaces `AppendOpen` and `AppendClose` of `CommandWriter`, which query and collection methods share.  A SQL Server collection method under `RestoresSessionIsolation` keeps its `try` and `finally` for the restore, without the open and the close.
- A repository's method checks after `AppendAcquire`.  A collection method with a borrowed connection reads its source before the return for an empty collection, so a source that is null throws there too.
- The setting is a value on `QueryMethod`, resolved from `QuerySettings` in `MethodPlanner`, and the phase files read it from the context.  It is not an `ExecutionCapabilities` flag, since it does not depend on the engine.
- The `<param>` documentation of `connection` says that the connection must be open, in place of saying that it is opened and closed.  The method's `<exception>` documentation lists the new throw.

## What changes

- **Settings**: a flag in `GeneratorParameters`, a switch on by default in `GeneratorParameterList`, a property of `QuerySettings`, and `schemas/settings-v1.schema.json`.
- **Site**: the parameter's section and its row of defaults in `reference/generator-parameters.md`, and the list of parameters in `diagnostics.md` (SQLSRC109 and SQLSRC019).  The statements that a closed connection is opened, in `reference/connection-methods.md`, `collection-methods.md`, `synchronous-methods.md`, `repositories.md` and `repository-connections.md`, and in `start/transactions.md` where it would mislead.  `reference/settings.md` and `reference/query-methods.md` where they list the parameters.
- **Architecture**: `docs/architecture/generator.md`, the query method's steps, a method that streams and a collection method.
- **Examples**: a query under `open-connection=off` in `Methods/` and one with a borrowed connection or a marked method in `Repository/`, in each example project, with their READMEs and their sidecars from `tools/describe-end-to-end.sh`.
- **Templater**: no code, as it reads no parameter's name.  Its corpus follows the `.sql` files that change.
- **`README.md`**: nothing found that needs a change.  Anything the implementation finds goes to the owner.

## Tests

- The parameter's reading, default, places and schema, as `list-padding` has, and `QuerySettings`.
- The generated text under `off` for a query method, a stream and a collection method, sync and async, and for each kind of connection source; under `on`, the existing expectations unchanged.
- The compile checks: no warning in the generated code, and the rows of awkward token names if a new local is added.
- On both databases: an open connection runs the query and is left open; a closed one throws, stays closed and runs nothing, for each kind of method and for each supplied source; an empty collection throws; a stream throws when its loop starts; a marked method's connection is disposed; a closed connection with its transaction gives the new message; a data source and a connection string still work under `off`.

## Left to the builder

- The names of the property on `QueryMethod` and of the writer's new members, and whether the message is an interpolated string or a concatenation, whichever raises no analyzer warning in a user's build.
- Which existing queries gain an `off` copy, by the rules of the end-to-end projects.
- The wording of the documentation, by the rules of `site/AGENTS.md`.
