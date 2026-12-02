using System;

namespace SqlSource.Tool.Describing.Describers;

/// <summary>
/// What a describer needs to open a session.  With the arguments of <see cref="IQueryDescriber.SecretsOf" /> and
/// <see cref="IQueryDescriber.RewriteOf" />, it is what holds a connection's value for a describer.
/// </summary>
/// <param name="Database">The logical name of the database, as the plan spells it.</param>
/// <param name="Connection">The connection's value.  A describer hands it to its driver and to nothing else.</param>
/// <param name="Exchange">What every call to the engine goes through.</param>
/// <param name="Time">The clock a describer measures with: the run's, so that a test can hold it still.</param>
internal sealed record OpenRequest(string Database, string Connection, IDescribeExchange Exchange, TimeProvider Time)
{
    /// <summary>
    /// The request without its connection: a record prints its members, and that one is a secret.
    /// </summary>
    public override string ToString() => $"OpenRequest {{ Database = {Database} }}";
}
