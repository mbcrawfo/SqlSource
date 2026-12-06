using System.Threading;
using System.Threading.Tasks;

namespace SqlSource.Tool.Describing.MySql;

// The calls of a describe: each is asked through the exchange by DescriberSession.AskAsync and written to the log where
// it happens, with how long it took by the run's clock.  Under a replay the event is written all the same.
internal sealed partial class MySqlFamilySession
{
    /// <summary>
    /// Asks <c>prepare</c> of the request's text and writes its event.  Internal so that the tests can ask it before a
    /// describe does.
    /// </summary>
    /// <param name="query">The name of the query, which the event names.</param>
    /// <param name="request">The text and the names of its parameters.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    internal Task<MySqlFamilyPrepareAnswer> PrepareAsync(
        string query,
        MySqlFamilyPrepareRequest request,
        CancellationToken cancellationToken
    ) =>
        AskAsync(
            MySqlFamilyCallNames.Prepare,
            request,
            _live.PrepareAsync,
            (asked, answer, durationMs) => MySqlFamilyEvents.Prepare(_log, query, asked, answer, durationMs),
            cancellationToken
        );
}
