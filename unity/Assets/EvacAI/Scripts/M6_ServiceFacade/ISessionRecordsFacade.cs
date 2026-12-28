using System.Collections.Generic;
using EvacAI.DataLogging;

namespace EvacAI.Facade
{
    /// <summary>
    /// What the researcher's records list (M5) needs from the facade.
    /// An interface so the list logic can be tested without Unity.
    /// </summary>
    public interface ISessionRecordsFacade
    {
        FacadeResult<SessionRecordPage> ListSessionRecords(
            string scenarioId,
            int limit,
            string cursor);

        FacadeResult<ExportResult> ExportSessionData(
            ExportFormat format,
            IReadOnlyList<string> sessionIds);
    }
}
