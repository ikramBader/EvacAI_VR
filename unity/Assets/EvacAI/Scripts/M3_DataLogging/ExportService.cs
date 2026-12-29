using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using EvacAI.Core;

namespace EvacAI.DataLogging
{
    /// <summary>
    /// M3 ExportService (FR-48): copy service plus manifest.
    ///
    /// Reads saved records through SessionRecordRepository and writes
    /// a new folder  .../EvacAI/exports/{exportId}/
    ///   JSON: the record files (and their .sha256 sidecars) copied
    ///         byte for byte, plus manifest.json
    ///   CSV : sessions.csv (one row per session), plus manifest.json
    ///
    /// Rules:
    ///  - Researcher only (BR-05, NFR-08).
    ///  - Originals are never changed (BR-04, FR-27): exports are copies.
    ///  - Everything is checked before anything is written, and the
    ///    export is built in a temporary folder and renamed at the end,
    ///    so a failure never leaves a partial export (NFR-11).
    ///  - A record whose .sha256 sidecar does not match is refused.
    ///    If a record has no sidecar it is still exported.
    /// </summary>
    public sealed class ExportService : IExportService
    {
        private const string CsvFileName = "sessions.csv";
        private const string ManifestFileName = "manifest.json";

        private static readonly UTF8Encoding Utf8 =
            new UTF8Encoding(false);

        private readonly SessionRecordRepository _records;
        private readonly string _exportsDirectory;
        private readonly Func<DateTime> _utcNow;

        public ExportService()
            : this(SessionRecordRepository.DefaultDirectory,
                Path.Combine(Application.persistentDataPath, "EvacAI", "exports"),
                () => DateTime.UtcNow)
        {
        }

        public ExportService(string rootDirectory)
            : this(
                Path.Combine(rootDirectory, "sessions"),
                Path.Combine(rootDirectory, "exports"),
                () => DateTime.UtcNow)
        {
        }

        public ExportService(
            string sessionsDirectory,
            string exportsDirectory,
            Func<DateTime> utcNow)
        {
            if (sessionsDirectory == null)
            {
                throw new ArgumentNullException(
                    nameof(sessionsDirectory));
            }

            _records = new SessionRecordRepository(sessionsDirectory);

            _exportsDirectory = exportsDirectory
                ?? throw new ArgumentNullException(
                    nameof(exportsDirectory));

            _utcNow = utcNow
                ?? throw new ArgumentNullException(nameof(utcNow));
        }

        public IReadOnlyList<ExportManifest> ListExports()
        {
            var items = new List<ExportManifest>();
            if (!Directory.Exists(_exportsDirectory)) return items;
            foreach (string folder in Directory.GetDirectories(_exportsDirectory, "exp-*"))
            {
                string file = Path.Combine(folder, ManifestFileName);
                if (!File.Exists(file)) continue;
                var manifest = JsonUtility.FromJson<ExportManifest>(File.ReadAllText(file));
                if (manifest != null && manifest.exportId == Path.GetFileName(folder))
                    items.Add(manifest);
            }
            items.Sort((a, b) => string.CompareOrdinal(b.createdAt, a.createdAt));
            return items;
        }

        public ExportResult Export(
            ExportFormat format,
            IReadOnlyList<string> sessionIds,
            IAuthService auth)
        {
            if (auth == null)
                throw new ArgumentNullException(nameof(auth));

            if (!auth.IsResearcherAuthenticated ||
                !auth.HasPermission(Permission.ExportData))
            {
                throw new UnauthorizedAccessException(
                    "Researcher access required.");
            }

            if (!Enum.IsDefined(typeof(ExportFormat), format))
                throw new ArgumentException("Unknown export format.");

            List<string> ids = CleanIds(sessionIds);

            // 1. Read and verify everything first (nothing is written).
            var records = new List<LoadedSessionRecord>();

            foreach (string id in ids)
                records.Add(_records.LoadVerified(id));

            // 2. Build the export in a temporary folder.
            DateTime now = _utcNow();

            Directory.CreateDirectory(_exportsDirectory);

            string exportId = NextExportId(now);
            string finalDirectory =
                Path.Combine(_exportsDirectory, exportId);
            string tempDirectory =
                Path.Combine(_exportsDirectory, ".tmp-" + exportId);

            var files = new List<string>();

            try
            {
                Directory.CreateDirectory(tempDirectory);

                if (format == ExportFormat.Json)
                    WriteJson(records, tempDirectory, files);
                else
                    WriteCsv(records, tempDirectory, files);

                var manifest = new ExportManifest
                {
                    exportId = exportId,
                    createdAt = now.ToString(
                        "yyyy-MM-dd'T'HH:mm:ss'Z'",
                        CultureInfo.InvariantCulture),
                    format = format == ExportFormat.Json
                        ? "JSON"
                        : "CSV",
                    sessionIds = ids.ToArray(),
                    files = files.ToArray()
                };

                File.WriteAllText(
                    Path.Combine(tempDirectory, ManifestFileName),
                    JsonUtility.ToJson(manifest, true),
                    Utf8);

                // 3. Publish: one rename, so the export appears whole.
                Directory.Move(tempDirectory, finalDirectory);
            }
            catch
            {
                TryDelete(tempDirectory);
                throw;
            }

            return new ExportResult(
                exportId,
                format,
                finalDirectory,
                ids,
                files);
        }

        private static List<string> CleanIds(
            IReadOnlyList<string> sessionIds)
        {
            if (sessionIds == null || sessionIds.Count == 0)
            {
                throw new ArgumentException(
                    "At least one session is required.");
            }

            var ids = new List<string>();

            foreach (string id in sessionIds)
            {
                if (!SessionRecordRepository.IsValidSessionId(id))
                    throw new ArgumentException("Invalid session id.");

                if (!ids.Contains(id))
                    ids.Add(id);
            }

            return ids;
        }

        private string NextExportId(DateTime now)
        {
            string stamp = now.ToString(
                "yyyyMMdd'T'HHmmss'Z'",
                CultureInfo.InvariantCulture);

            string id = "exp-" + stamp;
            int n = 2;

            while (Directory.Exists(
                Path.Combine(_exportsDirectory, id)))
            {
                id = "exp-" + stamp + "-" + n;
                n++;
            }

            return id;
        }

        private void WriteJson(
            List<LoadedSessionRecord> records,
            string directory,
            List<string> files)
        {
            foreach (LoadedSessionRecord r in records)
            {
                string jsonName = r.Id + ".json";

                File.WriteAllBytes(
                    Path.Combine(directory, jsonName), r.Bytes);

                files.Add(jsonName);

                if (r.HasSidecar)
                {
                    string sidecarName = r.Id + ".sha256";

                    File.Copy(
                        _records.SidecarPath(r.Id),
                        Path.Combine(directory, sidecarName));

                    files.Add(sidecarName);
                }
            }
        }

        private static void WriteCsv(
            List<LoadedSessionRecord> records,
            string directory,
            List<string> files)
        {
            var sb = new StringBuilder();

            sb.Append(
                "schemaVersion,sessionId,scenarioId,scenarioRevision," +
                "timestamp,outcome,exitReached,completionTimeSec," +
                "shortestPathLengthM,actualPathLengthM,pathEfficiency," +
                "routeJson\r\n");

            foreach (LoadedSessionRecord r in records)
            {
                SessionRecordData d = r.Data;

                sb.Append(Csv(d.schemaVersion)).Append(',')
                  .Append(Csv(d.sessionId)).Append(',')
                  .Append(Csv(d.scenarioId)).Append(',')
                  .Append(d.scenarioRevision.ToString(
                      CultureInfo.InvariantCulture)).Append(',')
                  .Append(Csv(d.timestamp)).Append(',')
                  .Append(Csv(d.outcome)).Append(',')
                  .Append(Csv(d.exitReached)).Append(',')
                  .Append(Num(d.completionTimeSec)).Append(',')
                  .Append(Num(d.shortestPathLengthM)).Append(',')
                  .Append(Num(d.actualPathLengthM)).Append(',')
                  .Append(d.pathEfficiency < 0
                      ? string.Empty
                      : Num(d.pathEfficiency)).Append(',')
                  .Append(Csv(RouteJson(d.route)))
                  .Append("\r\n");
            }

            File.WriteAllText(
                Path.Combine(directory, CsvFileName),
                sb.ToString(),
                Utf8);

            files.Add(CsvFileName);
        }

        private static string RouteJson(RoutePointData[] route)
        {
            var sb = new StringBuilder("[");

            if (route != null)
            {
                for (int i = 0; i < route.Length; i++)
                {
                    if (i > 0)
                        sb.Append(',');

                    RoutePointData p = route[i];

                    sb.Append("{\"t\":")
                      .Append(p.t.ToString(CultureInfo.InvariantCulture))
                      .Append(",\"x\":").Append(Num(p.x))
                      .Append(",\"y\":").Append(Num(p.y))
                      .Append(",\"z\":").Append(Num(p.z))
                      .Append('}');
                }
            }

            return sb.Append(']').ToString();
        }

        private static string Num(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string Csv(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
                return value;

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static void TryDelete(string directory)
        {
            try
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
            catch (Exception)
            {
                // Best effort: the original exception is more useful.
            }
        }
    }
}
