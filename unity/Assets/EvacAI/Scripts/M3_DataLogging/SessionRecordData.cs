using System;

namespace EvacAI.DataLogging
{
    /// <summary>
    /// Read model of sessions/{sessionId}.json (Phase 2, section 2.4).
    /// Used by ExportService to validate records and build the CSV.
    /// pathEfficiency is null in the file when the actual path length
    /// is 0; here that is represented as -1.
    /// </summary>
    [Serializable]
    public sealed class SessionRecordData
    {
        public string schemaVersion;
        public string sessionId;
        public string scenarioId;
        public int scenarioRevision;
        public string timestamp;
        public string outcome;
        public string exitReached;
        public float completionTimeSec;
        public float shortestPathLengthM;
        public float actualPathLengthM;
        public float pathEfficiency = -1f;
        public RoutePointData[] route;
    }

    [Serializable]
    public sealed class RoutePointData
    {
        public int t;
        public float x;
        public float y;
        public float z;
    }
}
