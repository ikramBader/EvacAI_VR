using System.Collections.Generic;
using EvacAI.DataLogging;

namespace EvacAI.Facade
{
    /// <summary>
    /// EV-21 (FR-48): the UI entry point for exporting session data.
    /// </summary>
    public partial class EvacAIFacade
    {
        public FacadeResult<ExportResult> ExportSessionData(
            ExportFormat format,
            IReadOnlyList<string> sessionIds)
        {
            return Service.ExportSessions(format, sessionIds);
        }
    }
}
