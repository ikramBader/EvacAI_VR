using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using EvacAI.Core;
using EvacAI.DataLogging;

namespace EvacAI.Tests.EditMode
{
    public class ExportServiceTests
    {
        private string _root;
        private string _sessions;
        private string _exports;
        private StubAuth _researcher;
        private ExportService _service;

        private sealed class StubAuth : IAuthService
        {
            public bool Researcher;

            public UserRole CurrentRole
            {
                get
                {
                    return Researcher
                        ? UserRole.Researcher
                        : UserRole.Participant;
                }
            }

            public bool IsResearcherAuthenticated
            {
                get { return Researcher; }
            }

            public int LockoutRemainingSeconds
            {
                get { return 0; }
            }

            public bool TryLoginWithPin(string pin)
            {
                return false;
            }

            public bool HasPermission(Permission permission)
            {
                return Researcher;
            }

            public void Logout()
            {
                Researcher = false;
            }
        }

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(
                Path.GetTempPath(),
                "evacai-export-" + Guid.NewGuid().ToString("N"));

            _sessions = Path.Combine(_root, "sessions");
            _exports = Path.Combine(_root, "exports");

            Directory.CreateDirectory(_sessions);

            _researcher = new StubAuth { Researcher = true };

            _service = new ExportService(
                _sessions,
                _exports,
                () => new DateTime(
                    2026, 6, 1, 10, 15, 0, DateTimeKind.Utc));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        // ---------------- helpers ----------------

        private static string Sha256Hex(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                var sb = new StringBuilder();

                foreach (byte b in sha.ComputeHash(bytes))
                    sb.Append(b.ToString("x2"));

                return sb.ToString();
            }
        }

        private string WriteSession(
            string id,
            string scenarioId = "drill_01",
            string efficiency = "0.82",
            bool sidecar = true)
        {
            string json =
                "{\"schemaVersion\":\"1.0\"," +
                "\"sessionId\":\"" + id + "\"," +
                "\"scenarioId\":\"" + scenarioId + "\"," +
                "\"scenarioRevision\":2," +
                "\"timestamp\":\"2026-06-01T10:15:00Z\"," +
                "\"outcome\":\"Completed\"," +
                "\"exitReached\":\"EXIT-B\"," +
                "\"completionTimeSec\":58.4," +
                "\"shortestPathLengthM\":12.5," +
                "\"actualPathLengthM\":15.25," +
                "\"pathEfficiency\":" + efficiency + "," +
                "\"route\":[{\"t\":0,\"x\":0,\"y\":0,\"z\":0}," +
                "{\"t\":1,\"x\":1.5,\"y\":0,\"z\":2}]}";

            byte[] bytes = new UTF8Encoding(false).GetBytes(json);
            string path = Path.Combine(_sessions, id + ".json");

            File.WriteAllBytes(path, bytes);

            if (sidecar)
            {
                File.WriteAllText(
                    Path.Combine(_sessions, id + ".sha256"),
                    Sha256Hex(bytes));
            }

            return path;
        }

        private static string Base64(string path)
        {
            return Convert.ToBase64String(File.ReadAllBytes(path));
        }

        private int ExportFolderCount()
        {
            return Directory.Exists(_exports)
                ? Directory.GetDirectories(_exports).Length
                : 0;
        }

        // ---------------- JSON export ----------------

        [Test]
        public void Json_CopiesRecordsSidecarsAndWritesManifest()
        {
            WriteSession("a1");
            WriteSession("b2");

            ExportResult result = _service.Export(
                ExportFormat.Json,
                new[] { "a1", "b2" },
                _researcher);

            Assert.AreEqual("exp-20260601T101500Z", result.ExportId);
            Assert.IsTrue(Directory.Exists(result.Directory));
            Assert.AreEqual(4, result.Files.Count);

            string folder = result.Directory;

            // Byte-for-byte copies, so the checksums still match.
            Assert.AreEqual(
                Base64(Path.Combine(_sessions, "a1.json")),
                Base64(Path.Combine(folder, "a1.json")));

            Assert.AreEqual(
                Base64(Path.Combine(_sessions, "b2.sha256")),
                Base64(Path.Combine(folder, "b2.sha256")));

            ExportManifest manifest = JsonUtility.FromJson<ExportManifest>(
                File.ReadAllText(Path.Combine(folder, "manifest.json")));

            Assert.AreEqual("1.0", manifest.schemaVersion);
            Assert.AreEqual("exp-20260601T101500Z", manifest.exportId);
            Assert.AreEqual("2026-06-01T10:15:00Z", manifest.createdAt);
            Assert.AreEqual("JSON", manifest.format);
            Assert.AreEqual(2, manifest.sessionIds.Length);
            Assert.AreEqual(4, manifest.files.Length);
        }

        [Test]
        public void Json_LeavesOriginalsUntouched_AndNoTempFolder()
        {
            string original = WriteSession("a1");
            string before = Base64(original);

            _service.Export(
                ExportFormat.Json, new[] { "a1" }, _researcher);

            Assert.AreEqual(before, Base64(original));
            Assert.AreEqual(1, ExportFolderCount());

            foreach (string dir in Directory.GetDirectories(_exports))
                Assert.IsFalse(Path.GetFileName(dir).StartsWith(".tmp"));
        }

        [Test]
        public void Json_RecordWithoutSidecar_IsStillExported()
        {
            WriteSession("a1", sidecar: false);

            ExportResult result = _service.Export(
                ExportFormat.Json, new[] { "a1" }, _researcher);

            Assert.AreEqual(1, result.Files.Count);
            Assert.AreEqual("a1.json", result.Files[0]);
        }

        // ---------------- CSV export ----------------

        [Test]
        public void Csv_WritesOneRowPerSession_WithRouteJson()
        {
            WriteSession("a1");
            WriteSession("b2");

            ExportResult result = _service.Export(
                ExportFormat.Csv,
                new[] { "a1", "b2" },
                _researcher);

            Assert.AreEqual(1, result.Files.Count);
            Assert.AreEqual("sessions.csv", result.Files[0]);

            string[] lines = File.ReadAllText(
                    Path.Combine(result.Directory, "sessions.csv"))
                .Split(
                    new[] { "\r\n" },
                    StringSplitOptions.RemoveEmptyEntries);

            Assert.AreEqual(3, lines.Length);

            Assert.AreEqual(
                "schemaVersion,sessionId,scenarioId,scenarioRevision," +
                "timestamp,outcome,exitReached,completionTimeSec," +
                "shortestPathLengthM,actualPathLengthM,pathEfficiency," +
                "routeJson",
                lines[0]);

            Assert.AreEqual(
                "1.0,a1,drill_01,2,2026-06-01T10:15:00Z,Completed," +
                "EXIT-B,58.4,12.5,15.25,0.82," +
                "\"[{\"\"t\"\":0,\"\"x\"\":0,\"\"y\"\":0,\"\"z\"\":0}," +
                "{\"\"t\"\":1,\"\"x\"\":1.5,\"\"y\"\":0,\"\"z\"\":2}]\"",
                lines[1]);

            Assert.IsTrue(lines[2].StartsWith("1.0,b2,"));

            ExportManifest manifest = JsonUtility.FromJson<ExportManifest>(
                File.ReadAllText(
                    Path.Combine(result.Directory, "manifest.json")));

            Assert.AreEqual("CSV", manifest.format);
        }

        [Test]
        public void Csv_NullPathEfficiency_BecomesAnEmptyCell()
        {
            WriteSession("a1", efficiency: "null");

            ExportResult result = _service.Export(
                ExportFormat.Csv, new[] { "a1" }, _researcher);

            string csv = File.ReadAllText(
                Path.Combine(result.Directory, "sessions.csv"));

            Assert.IsTrue(csv.Contains("15.25,,\"[{"));
        }

        // ---------------- rules ----------------

        [Test]
        public void Participant_CannotExport_BR05()
        {
            WriteSession("a1");
            _researcher.Researcher = false;

            Assert.Throws<UnauthorizedAccessException>(() =>
                _service.Export(
                    ExportFormat.Json, new[] { "a1" }, _researcher));

            Assert.AreEqual(0, ExportFolderCount());
        }

        [Test]
        public void UnknownSession_Throws_AndCreatesNothing()
        {
            WriteSession("a1");

            Assert.Throws<FileNotFoundException>(() =>
                _service.Export(
                    ExportFormat.Json,
                    new[] { "a1", "missing" },
                    _researcher));

            Assert.AreEqual(0, ExportFolderCount());
        }

        [Test]
        public void TamperedRecord_IsRefused_AndCreatesNothing()
        {
            string path = WriteSession("a1");

            File.AppendAllText(path, " ");

            Assert.Throws<InvalidDataException>(() =>
                _service.Export(
                    ExportFormat.Json, new[] { "a1" }, _researcher));

            Assert.AreEqual(0, ExportFolderCount());
        }

        [Test]
        public void RecordWithWrongSessionId_IsRefused()
        {
            WriteSession("zz");

            File.Move(
                Path.Combine(_sessions, "zz.json"),
                Path.Combine(_sessions, "a1.json"));

            Assert.Throws<InvalidDataException>(() =>
                _service.Export(
                    ExportFormat.Json, new[] { "a1" }, _researcher));
        }

        [Test]
        public void InvalidSessionIds_AreRefused()
        {
            Assert.Throws<ArgumentException>(() =>
                _service.Export(
                    ExportFormat.Json,
                    new[] { "../evil" },
                    _researcher));

            Assert.Throws<ArgumentException>(() =>
                _service.Export(
                    ExportFormat.Json, new[] { "" }, _researcher));

            Assert.Throws<ArgumentException>(() =>
                _service.Export(
                    ExportFormat.Json, new string[0], _researcher));
        }

        [Test]
        public void DuplicateIds_AreExportedOnce()
        {
            WriteSession("a1");

            ExportResult result = _service.Export(
                ExportFormat.Json,
                new[] { "a1", "a1" },
                _researcher);

            Assert.AreEqual(1, result.SessionIds.Count);
            Assert.AreEqual(2, result.Files.Count);
        }

        [Test]
        public void TwoExportsInTheSameSecond_GetDifferentFolders()
        {
            WriteSession("a1");

            ExportResult first = _service.Export(
                ExportFormat.Json, new[] { "a1" }, _researcher);

            ExportResult second = _service.Export(
                ExportFormat.Json, new[] { "a1" }, _researcher);

            Assert.AreEqual("exp-20260601T101500Z", first.ExportId);
            Assert.AreEqual("exp-20260601T101500Z-2", second.ExportId);
            Assert.AreEqual(2, ExportFolderCount());
        }

        [Test]
        public void WhenTheExportsPathIsAFile_ThrowsIOException_NoFolder()
        {
            WriteSession("a1");
            File.WriteAllText(_exports, "not a folder");

            Assert.Catch<IOException>(() =>
                _service.Export(
                    ExportFormat.Json, new[] { "a1" }, _researcher));

            Assert.IsFalse(Directory.Exists(_exports));
        }
    }
}
