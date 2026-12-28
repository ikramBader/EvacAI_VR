using System.Collections.Generic;
using EvacAI.Core;

namespace EvacAI.DataLogging
{
    /// <summary>
    /// Result of checking a saved record against its .sha256 sidecar
    /// (FR-27, BR-04).
    /// </summary>
    public enum RecordIntegrity
    {
        /// <summary>Sidecar exists and matches.</summary>
        Verified,

        /// <summary>No sidecar to check against.</summary>
        NoChecksum,

        /// <summary>Sidecar exists but does not match: file changed.</summary>
        Mismatch,

        /// <summary>The file could not be read or is not a valid record.</summary>
        Unreadable
    }

    /// <summary>One line of the saved-records list (FR-48).</summary>
    public sealed class SessionRecordSummary
    {
        public string SessionId { get; }
        public string ScenarioId { get; }
        public int ScenarioRevision { get; }
        public string Timestamp { get; }
        public string Outcome { get; }
        public string ExitReached { get; }
        public float CompletionTimeSec { get; }

        /// <summary>-1 when the record has no path efficiency (null).</summary>
        public float PathEfficiency { get; }

        public RecordIntegrity Integrity { get; }

        /// <summary>
        /// Only verified records and records without a checksum can be
        /// exported (ExportService refuses the others).
        /// </summary>
        public bool CanExport
        {
            get
            {
                return Integrity == RecordIntegrity.Verified ||
                       Integrity == RecordIntegrity.NoChecksum;
            }
        }

        public SessionRecordSummary(
            string sessionId,
            string scenarioId,
            int scenarioRevision,
            string timestamp,
            string outcome,
            string exitReached,
            float completionTimeSec,
            float pathEfficiency,
            RecordIntegrity integrity)
        {
            SessionId = sessionId;
            ScenarioId = scenarioId;
            ScenarioRevision = scenarioRevision;
            Timestamp = timestamp;
            Outcome = outcome;
            ExitReached = exitReached;
            CompletionTimeSec = completionTimeSec;
            PathEfficiency = pathEfficiency;
            Integrity = integrity;
        }
    }

    public sealed class SessionRecordPage
    {
        public IReadOnlyList<SessionRecordSummary> Items { get; }

        /// <summary>Pass to the next call, or null on the last page.</summary>
        public string NextCursor { get; }

        /// <summary>Number of records matching the filter (all pages).</summary>
        public int TotalCount { get; }

        public SessionRecordPage(
            IReadOnlyList<SessionRecordSummary> items,
            string nextCursor,
            int totalCount)
        {
            Items = items;
            NextCursor = nextCursor;
            TotalCount = totalCount;
        }
    }

    /// <summary>A record read from disk and checked.</summary>
    public sealed class LoadedSessionRecord
    {
        public string Id { get; }

        public string Checksum => SessionRecordRepository.Sha256Hex(Bytes);

        /// <summary>The exact bytes of the .json file.</summary>
        public byte[] Bytes { get; }

        /// <summary>True when a .sha256 sidecar exists and matched.</summary>
        public bool HasSidecar { get; }

        public SessionRecordData Data { get; }

        public LoadedSessionRecord(
            string id,
            byte[] bytes,
            bool hasSidecar,
            SessionRecordData data)
        {
            Id = id;
            Bytes = bytes;
            HasSidecar = hasSidecar;
            Data = data;
        }
    }

    /// <summary>Read-only access to saved session records.</summary>
    public interface ISessionRecordRepository
    {
        LoadedSessionRecord LoadVerified(string id);

        /// <summary>
        /// Lists saved records, newest first. Researcher only.
        /// </summary>
        SessionRecordPage List(
            IAuthService auth,
            string scenarioId,
            int limit,
            string cursor);
    }
}
