using System;
using System.Collections.Generic;
using System.IO;
using EvacAI.Core;
using EvacAI.DataLogging;

namespace EvacAI.Facade
{
    /// <summary>
    /// EV-21 (FR-48): export of saved session records. Part of
    /// FacadeService, kept in its own file.
    /// </summary>
    public sealed partial class FacadeService
    {
        public FacadeResult<IReadOnlyList<ExportManifest>> ListExports()
        {
            var denied = Require(Permission.ExportData);
            if (denied != null) return Fail<IReadOnlyList<ExportManifest>>(denied);
            try { return FacadeResult<IReadOnlyList<ExportManifest>>.Success(Exporter.ListExports()); }
            catch (Exception ex) { return Fail<IReadOnlyList<ExportManifest>>(ErrorMapper.Map(ex)); }
        }

        private IExportService _exporter;

        /// <summary>
        /// Defaults to the on-device ExportService. Tests replace it
        /// with one that points at a temporary folder.
        /// </summary>
        public IExportService Exporter
        {
            get { return _exporter ?? (_exporter = new ExportService()); }
            set { _exporter = value; }
        }

        /// <summary>
        /// POST /exports. Researcher only. Copies the chosen saved
        /// records into a new export folder; saved records are never
        /// changed.
        /// </summary>
        public FacadeResult<ExportResult> ExportSessions(
            ExportFormat format,
            IReadOnlyList<string> sessionIds)
        {
            FacadeResult denied = Require(Permission.ExportData);

            if (denied != null)
                return Fail<ExportResult>(denied);

            try
            {
                return FacadeResult<ExportResult>.Created(
                    Exporter.Export(format, sessionIds, _auth));
            }
            catch (Exception ex)
            {
                if (IsWriteFailure(ex))
                {
                    return FacadeResult<ExportResult>.Failed(
                        FacadeStatus.Internal,
                        FacadeErrorCode.ExportWriteFailed,
                        "Export could not be written.");
                }

                return Fail<ExportResult>(ErrorMapper.Map(ex));
            }
        }

        // The role was already checked above, so an
        // UnauthorizedAccessException here comes from the file system,
        // not from RBAC. A missing session file is a 404, not a write
        // failure.
        private static bool IsWriteFailure(Exception ex)
        {
            if (ex is FileNotFoundException)
                return false;

            return ex is IOException ||
                   ex is UnauthorizedAccessException;
        }
    }
}
