using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using EvacAI.Core;

namespace EvacAI.DataLogging
{
    /// <summary>
    /// M3 ExportService (FR-48): copy service plus manifest.
    ///
    /// Reads saved records from  .../EvacAI/sessions/{sessionId}.json
    /// and writes a new folder     .../EvacAI/exports/{exportId}/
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
        private const string SupportedSchema = "1.0";
        private const string CsvFileName = "sessions.csv";
        private const string ManifestFileName = "manifest.json";

        private static readonly Regex SessionIdPattern =
            new Regex(@"\A[A-Za-z0-9-]{1,64}\z");

        // JsonUtility cannot read null into a float, so a null
        // pathEfficiency is turned into -1 before parsing.
        private static readonly Regex NullEfficiency =
            new Regex("\"pathEfficiency\"\\s*:\\s*null");

        private static readonly UTF8Encoding Utf8 =
            new UTF8Encoding(false);

        private readonly string _sessionsDirectory;
        private readonly string _exportsDirectory;
        private readonly Func<DateTime> _utcNow;

        public ExportService()
            : this(Path.Combine(
                Application.persistentDataPath,
                "EvacAI"))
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
            _sessionsDirectory = sessionsDirectory
                ?? throw new ArgumentNullException(
                    nameof(sessionsDirectory));

            _exportsDirectory = exportsDirectory
                ?? throw new ArgumentNullException(
                    nameof(exportsDirectory));

            _utcNow = utcNow
                ?? throw new ArgumentNullException(nameof(utcNow));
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
            var records = new List<LoadedRecord>();

            foreach (string id in ids)
                records.Add(Load(id));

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

        // ------------------------------------------------------------
        // Reading and checking records
        // ------------------------------------------------------------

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
                if (id == null || !SessionIdPattern.IsMatch(id))
                    throw new ArgumentException("Invalid session id.");

                if (!ids.Contains(id))
                    ids.Add(id);
            }

            return ids;
        }

        private LoadedRecord Load(string id)
        {
            string jsonPath =
                Path.Combine(_sessionsDirectory, id + ".json");

            if (!File.Exists(jsonPath))
            {
                throw new FileNotFoundException(
                    "Session record not found: " + id);
            }

            byte[] bytes = File.ReadAllBytes(jsonPath);

            string sidecarPath = SidecarPath(id);
            bool hasSidecar = File.Exists(sidecarPath);

            if (hasSidecar)
            {
                string expected = File.ReadAllText(sidecarPath)
                    .Trim()
                    .ToLowerInvariant();

                if (expected != Sha256Hex(bytes))
                {
                    throw new InvalidDataException(
                        "Record failed the integrity check: " + id);
                }
            }

            return new LoadedRecord(
                id, bytes, hasSidecar, Parse(bytes, id));
        }

        private string SidecarPath(string id)
        {
            return Path.Combine(_sessionsDirectory, id + ".sha256");
        }

        private static SessionRecordData Parse(byte[] bytes, string id)
        {
            string text = Utf8.GetString(bytes);

            if (text.Length > 0 && text[0] == '\uFEFF')
                text = text.Substring(1);

            text = NullEfficiency.Replace(
                text, "\"pathEfficiency\":-1");

            SessionRecordData record;

            try
            {
                record = JsonUtility.FromJson<SessionRecordData>(text);
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException(
                    "Record is not valid JSON: " + id);
            }

            if (record == null || record.sessionId != id)
            {
                throw new InvalidDataException(
                    "Record does not match its file name: " + id);
            }

            if (record.schemaVersion != SupportedSchema)
            {
                throw new InvalidDataException(
                    "Unsupported schemaVersion in record: " + id);
            }

            return record;
        }

        private static string Sha256Hex(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);

                foreach (byte b in hash)
                    sb.Append(b.ToString("x2"));

                return sb.ToString();
            }
        }

        // ------------------------------------------------------------
        // Writing
        // ------------------------------------------------------------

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
            List<LoadedRecord> records,
            string directory,
            List<string> files)
        {
            foreach (LoadedRecord r in records)
            {
                string jsonName = r.Id + ".json";

                File.WriteAllBytes(
                    Path.Combine(directory, jsonName), r.Bytes);

                files.Add(jsonName);

                if (r.HasSidecar)
                {
                    string sidecarName = r.Id + ".sha256";

                    File.Copy(
                        SidecarPath(r.Id),
                        Path.Combine(directory, sidecarName));

                    files.Add(sidecarName);
                }
            }
        }

        private static void WriteCsv(
            List<LoadedRecord> records,
            string directory,
            List<string> files)
        {
            var sb = new StringBuilder();

            sb.Append(
                "schemaVersion,sessionId,scenarioId,scenarioRevision," +
                "timestamp,outcome,exitReached,completionTimeSec," +
                "shortestPathLengthM,actualPathLengthM,pathEfficiency," +
                "routeJson\r\n");

            foreach (LoadedRecord r in records)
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

        private sealed class LoadedRecord
        {
            public string Id { get; }
            public byte[] Bytes { get; }
            public bool HasSidecar { get; }
            public SessionRecordData Data { get; }

            public LoadedRecord(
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
    }
}
