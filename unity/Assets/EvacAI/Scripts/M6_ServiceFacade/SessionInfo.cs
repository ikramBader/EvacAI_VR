namespace EvacAI.Facade
{
    /// <summary>
    /// Returned when a session starts (Phase 2, IF-3: POST /sessions).
    /// Contains no personal data (NFR-09).
    /// </summary>
    public sealed class SessionInfo
    {
        public string SessionId { get; }

        public string ScenarioId { get; }

        public int ScenarioRevision { get; }

        public int TimeLimitSec { get; }

        public SessionInfo(
            string sessionId,
            string scenarioId,
            int scenarioRevision,
            int timeLimitSec)
        {
            SessionId = sessionId;
            ScenarioId = scenarioId;
            ScenarioRevision = scenarioRevision;
            TimeLimitSec = timeLimitSec;
        }
    }
}
