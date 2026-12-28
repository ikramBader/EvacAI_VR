using System;
using System.IO;
using EvacAI.Core;
using EvacAI.DataLogging;

namespace EvacAI.Facade
{
    /// <summary>
    /// EV-22 (FR-48): researcher views the list of saved session
    /// records. Part of FacadeService, kept in its own file.
    /// </summary>
    public sealed partial class FacadeService
    {
        public FacadeResult<LoadedSessionRecord> GetRecord(string id)
        {
            var denied = Require(Permission.ExportData);
            if (denied != null) return Fail<LoadedSessionRecord>(denied);
            try { return FacadeResult<LoadedSessionRecord>.Success(Records.LoadVerified(id)); }
            catch (Exception ex) { return Fail<LoadedSessionRecord>(ErrorMapper.Map(ex)); }
        }

        private ISessionRecordRepository _records;

        /// <summary>
        /// Defaults to the on-device repository. Tests replace it with
        /// one that points at a temporary folder.
        /// </summary>
        public ISessionRecordRepository Records
        {
            get
            {
                return _records
                    ?? (_records = new SessionRecordRepository());
            }
            set { _records = value; }
        }

        /// <summary>
        /// GET /session-records. Researcher only. Read-only: it never
        /// changes a record.
        /// </summary>
        public FacadeResult<SessionRecordPage> ListSessionRecords(
            string scenarioId,
            int limit,
            string cursor)
        {
            FacadeResult denied = Require(Permission.ExportData);

            if (denied != null)
                return Fail<SessionRecordPage>(denied);

            try
            {
                return FacadeResult<SessionRecordPage>.Success(
                    Records.List(_auth, scenarioId, limit, cursor));
            }
            catch (Exception ex)
            {
                // The role was already checked, so this is the file
                // system, not RBAC.
                if (ex is IOException ||
                    ex is UnauthorizedAccessException)
                {
                    return FacadeResult<SessionRecordPage>.Failed(
                        FacadeStatus.Internal,
                        FacadeErrorCode.Internal,
                        "Session records could not be read.");
                }

                return Fail<SessionRecordPage>(ErrorMapper.Map(ex));
            }
        }
    }
}
