using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using EvacAI.Core;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("EvacAI.Tests.EditMode")]

namespace EvacAI.DataLogging
{
    /// <summary>
    /// M3: read-only access to .../EvacAI/sessions/{sessionId}.json
    /// (Phase 2, section 3.1). Migration only adds verified missing records
    /// (BR-04, FR-27). Used by the records list (EV-22) and by
    /// ExportService (EV-21).
    /// </summary>
    public sealed class SessionRecordRepository : ISessionRecordRepository
    {
        public const int DefaultLimit = 20;
        public const int MaxLimit = 100;

        private const string SupportedSchema = "1.0";

        private static readonly Regex SessionIdPattern =
            new Regex(@"\A[A-Za-z0-9-]{1,64}\z");

        private static readonly Regex ScenarioIdPattern =
            new Regex(@"\A[A-Za-z0-9_-]{1,64}\z");

        // JsonUtility cannot read null into a float, so a null
        // pathEfficiency is turned into -1 before parsing.
        private static readonly Regex NullEfficiency =
            new Regex("\"pathEfficiency\"\\s*:\\s*null");

        private static readonly UTF8Encoding Utf8 =
            new UTF8Encoding(false);

        private readonly string _sessionsDirectory;

#if UNITY_ANDROID && !UNITY_EDITOR
        static string privateDirectory;
#endif
        internal static string DefaultDirectory
        {
            get
            {
                string legacy = Path.Combine(Application.persistentDataPath, "EvacAI", "sessions");
#if UNITY_ANDROID && !UNITY_EDITOR
                if (privateDirectory != null) return privateDirectory;
                // Keep originals in the app sandbox, separate from USB-visible exports.
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var files = activity.Call<AndroidJavaObject>("getFilesDir"))
                {
                    string target = Path.Combine(files.Call<string>("getAbsolutePath"), "EvacAI", "sessions");
                    Directory.CreateDirectory(target);
                    if (Directory.Exists(legacy))
                        ImportVerified(legacy, target);
                    privateDirectory = target;
                    return target;
                }
#else
                return legacy;
#endif
            }
        }

        internal static void ImportVerified(string source, string target)
        {
            var old = new SessionRecordRepository(source);
            foreach (var file in Directory.GetFiles(source, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(file);
                if (!SessionIdPattern.IsMatch(id) || File.Exists(Path.Combine(target, id + ".json"))) continue;
                try
                {
                    var record = old.LoadVerified(id);
                    if (!record.HasSidecar) { Debug.LogWarning("Skipping unverified legacy session."); continue; }
                    TrialLogger.Save(target, id, record.Bytes);
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is FormatException)
                {
                    Debug.LogWarning("Legacy session could not be imported: " + ex.GetType().Name);
                }
            }
        }

        public SessionRecordRepository()
            : this(DefaultDirectory)
        {
        }

        public SessionRecordRepository(string sessionsDirectory)
        {
            _sessionsDirectory = sessionsDirectory
                ?? throw new ArgumentNullException(
                    nameof(sessionsDirectory));
        }

        public static bool IsValidSessionId(string id)
        {
            return id != null && SessionIdPattern.IsMatch(id);
        }

        public string SidecarPath(string id)
        {
            return Path.Combine(_sessionsDirectory, id + ".sha256");
        }

        // ------------------------------------------------------------
        // List (EV-22)
        // ------------------------------------------------------------

        public SessionRecordPage List(
            IAuthService auth,
            string scenarioId,
            int limit,
            string cursor)
        {
            if (auth == null)
                throw new ArgumentNullException(nameof(auth));

            if (!auth.IsResearcherAuthenticated ||
                !auth.HasPermission(Permission.ExportData))
            {
                throw new UnauthorizedAccessException(
                    "Researcher access required.");
            }

            if (limit < 1 || limit > MaxLimit)
            {
                throw new ArgumentException(
                    "limit must be between 1 and " + MaxLimit + ".");
            }

            int offset = ParseCursor(cursor);

            if (scenarioId != null &&
                !ScenarioIdPattern.IsMatch(scenarioId))
            {
                throw new ArgumentException("Invalid scenarioId.");
            }

            var all = new List<SessionRecordSummary>();

            if (Directory.Exists(_sessionsDirectory))
            {
                foreach (string path in
                         Directory.GetFiles(
                             _sessionsDirectory, "*.json"))
                {
                    string id = Path.GetFileNameWithoutExtension(path);

                    if (!IsValidSessionId(id))
                        continue;

                    SessionRecordSummary summary = Summarize(id);

                    if (scenarioId == null ||
                        summary.ScenarioId == scenarioId)
                    {
                        all.Add(summary);
                    }
                }
            }

            // Newest first. Timestamps are ISO 8601 UTC, so a plain
            // string comparison orders them. Unreadable records have
            // no timestamp and go last.
            all.Sort(delegate (
                SessionRecordSummary a, SessionRecordSummary b)
            {
                int c = string.CompareOrdinal(
                    b.Timestamp ?? string.Empty,
                    a.Timestamp ?? string.Empty);

                return c != 0
                    ? c
                    : string.CompareOrdinal(a.SessionId, b.SessionId);
            });

            var items = new List<SessionRecordSummary>();

            for (int i = offset;
                 i < all.Count && items.Count < limit;
                 i++)
            {
                items.Add(all[i]);
            }

            int end = offset + items.Count;

            string next = end < all.Count
                ? end.ToString(
                    System.Globalization.CultureInfo.InvariantCulture)
                : null;

            return new SessionRecordPage(items, next, all.Count);
        }

        private static int ParseCursor(string cursor)
        {
            if (string.IsNullOrEmpty(cursor))
                return 0;

            int offset;

            if (!int.TryParse(
                    cursor,
                    System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out offset))
            {
                throw new ArgumentException("Invalid cursor.");
            }

            return offset;
        }

        private SessionRecordSummary Summarize(string id)
        {
            byte[] bytes;
            ChecksumState checksum;

            try
            {
                bytes = File.ReadAllBytes(JsonPath(id));
                checksum = Checksum(id, bytes);
            }
            catch (IOException)
            {
                return Unreadable(id);
            }
            catch (UnauthorizedAccessException)
            {
                return Unreadable(id);
            }

            SessionRecordData d;

            try
            {
                d = Parse(bytes, id);
            }
            catch (InvalidDataException)
            {
                return Unreadable(id);
            }

            RecordIntegrity integrity =
                checksum == ChecksumState.Match
                    ? RecordIntegrity.Verified
                    : checksum == ChecksumState.Mismatch
                        ? RecordIntegrity.Mismatch
                        : RecordIntegrity.NoChecksum;

            return new SessionRecordSummary(
                id,
                d.scenarioId,
                d.scenarioRevision,
                d.timestamp,
                d.outcome,
                d.exitReached,
                d.completionTimeSec,
                d.pathEfficiency,
                integrity);
        }

        private static SessionRecordSummary Unreadable(string id)
        {
            return new SessionRecordSummary(
                id,
                null,
                0,
                null,
                null,
                null,
                0f,
                -1f,
                RecordIntegrity.Unreadable);
        }

        // ------------------------------------------------------------
        // Load one record (used by ExportService, EV-21)
        // ------------------------------------------------------------

        /// <summary>
        /// Reads a record and checks it. Throws FileNotFoundException
        /// when it does not exist, InvalidDataException when it is
        /// damaged, was changed, or is not a valid record.
        /// </summary>
        public LoadedSessionRecord LoadVerified(string id)
        {
            string jsonPath = JsonPath(id);

            if (!File.Exists(jsonPath))
            {
                throw new FileNotFoundException(
                    "Session record not found: " + id);
            }

            byte[] bytes = File.ReadAllBytes(jsonPath);
            ChecksumState checksum = Checksum(id, bytes);

            if (checksum == ChecksumState.Mismatch)
            {
                throw new InvalidDataException(
                    "Record failed the integrity check: " + id);
            }

            return new LoadedSessionRecord(
                id,
                bytes,
                checksum == ChecksumState.Match,
                Parse(bytes, id));
        }

        private string JsonPath(string id)
        {
            return Path.Combine(_sessionsDirectory, id + ".json");
        }

        private enum ChecksumState
        {
            None,
            Match,
            Mismatch
        }

        private ChecksumState Checksum(string id, byte[] bytes)
        {
            string sidecar = SidecarPath(id);

            if (!File.Exists(sidecar))
                return ChecksumState.None;

            string expected = File.ReadAllText(sidecar)
                .Trim()
                .ToLowerInvariant();

            return expected == Sha256Hex(bytes)
                ? ChecksumState.Match
                : ChecksumState.Mismatch;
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

        internal static string Sha256Hex(byte[] bytes)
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
    }
}
