using System;
using System.Collections.Generic;
using EvacAI.Core;

namespace EvacAI.DataLogging
{
    public enum ExportFormat
    {
        Json,
        Csv
    }

    /// <summary>What an export produced (Phase 2, IF-5: POST /exports).</summary>
    public sealed class ExportResult
    {
        public string ExportId { get; }

        public ExportFormat Format { get; }

        /// <summary>Full path of the export folder.</summary>
        public string Directory { get; }

        public IReadOnlyList<string> SessionIds { get; }

        /// <summary>Data files copied or written (not manifest.json).</summary>
        public IReadOnlyList<string> Files { get; }

        public ExportResult(
            string exportId,
            ExportFormat format,
            string directory,
            IReadOnlyList<string> sessionIds,
            IReadOnlyList<string> files)
        {
            ExportId = exportId;
            Format = format;
            Directory = directory;
            SessionIds = sessionIds;
            Files = files;
        }
    }

    public interface IExportService
    {
        IReadOnlyList<ExportManifest> ListExports();

        /// <summary>
        /// Copies saved session records into a new export folder
        /// (FR-48). Researcher only.
        /// </summary>
        ExportResult Export(
            ExportFormat format,
            IReadOnlyList<string> sessionIds,
            IAuthService auth);
    }

    /// <summary>
    /// exports/{exportId}/manifest.json (Phase 2, section 2.7).
    /// </summary>
    [Serializable]
    public sealed class ExportManifest
    {
        public string schemaVersion = "1.0";
        public string exportId;
        public string createdAt;
        public string format;
        public string[] sessionIds;
        public string[] files;
    }
}
