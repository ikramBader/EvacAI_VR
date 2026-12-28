using EvacAI.DataLogging;

namespace EvacAI.Facade
{
    /// <summary>
    /// EV-22 (FR-48): the UI entry point for the saved-records list.
    /// ExportSessionData (EV-21) is in EvacAIFacade.Export.cs.
    /// </summary>
    public partial class EvacAIFacade : ISessionRecordsFacade
    {
        public FacadeResult<SessionRecordPage> ListSessionRecords(
            string scenarioId,
            int limit,
            string cursor)
        {
            return Service.ListSessionRecords(
                scenarioId, limit, cursor);
        }
    }
}
