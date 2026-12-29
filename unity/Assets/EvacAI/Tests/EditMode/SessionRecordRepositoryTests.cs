using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using EvacAI.Core;
using EvacAI.DataLogging;

namespace EvacAI.Tests.EditMode
{
    public class SessionRecordRepositoryTests
    {
        private string _root;
        private string _sessions;
        private StubAuth _researcher;
        private SessionRecordRepository _repository;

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
                "evacai-records-" + Guid.NewGuid().ToString("N"));

            _sessions = Path.Combine(_root, "sessions");

            Directory.CreateDirectory(_sessions);

            _researcher = new StubAuth { Researcher = true };
            _repository = new SessionRecordRepository(_sessions);
        }

        [Test]
        public void MigrationPreservesOriginalAndRejectsUnverifiedFiles()
        {
            string target = Path.Combine(_root, "private");
            WriteSession("good");
            WriteSession("missing", sidecar: false);
            File.AppendAllText(WriteSession("changed"), " ");
            SessionRecordRepository.ImportVerified(_sessions, target);
            var migrated = new SessionRecordRepository(target);
            var original = migrated.LoadVerified("good");
            Assert.True(original.HasSidecar);
            Assert.AreEqual(1, Directory.GetFiles(target, "*.json").Length);
            WriteSession("good", scenarioId: "other");
            SessionRecordRepository.ImportVerified(_sessions, target);
            CollectionAssert.AreEqual(original.Bytes, migrated.LoadVerified("good").Bytes);
            foreach (string file in Directory.GetFiles(target))
            {
                Assert.True(new FileInfo(file).IsReadOnly);
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        [Test]
        public void RoutePagesIncludeIntermediateSamplesAndWrap()
        {
            const string route = "start > north > hall > door > end";
            Assert.AreEqual("Route 1/2   start > north > hall",
                EvacAI.SummaryUI.TrialSummaryText.RoutePage(route, 0, out int count));
            Assert.AreEqual(2, count);
            Assert.AreEqual("Route 2/2   door > end",
                EvacAI.SummaryUI.TrialSummaryText.RoutePage(route, 1, out _));
            StringAssert.Contains("north", EvacAI.SummaryUI.TrialSummaryText.RoutePage(route, 2, out _));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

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
            string timestamp = "2026-06-01T10:15:00Z",
            string scenarioId = "drill_01",
            string efficiency = "0.82",
            bool sidecar = true)
        {
            string json =
                "{\"schemaVersion\":\"1.0\"," +
                "\"sessionId\":\"" + id + "\"," +
                "\"scenarioId\":\"" + scenarioId + "\"," +
                "\"scenarioRevision\":2," +
                "\"timestamp\":\"" + timestamp + "\"," +
                "\"outcome\":\"Completed\"," +
                "\"exitReached\":\"EXIT-B\"," +
                "\"completionTimeSec\":58.4," +
                "\"shortestPathLengthM\":12.5," +
                "\"actualPathLengthM\":15.25," +
                "\"pathEfficiency\":" + efficiency + "," +
                "\"route\":[]}";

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

        private SessionRecordPage List(
            string scenarioId = null,
            int limit = 20,
            string cursor = null)
        {
            return _repository.List(
                _researcher, scenarioId, limit, cursor);
        }

        // ---------------- listing ----------------

        [Test]
        public void List_ReturnsNewestFirst_WithSummaryFields()
        {
            WriteSession("old1", "2026-06-01T10:00:00Z");
            WriteSession("new1", "2026-06-03T09:00:00Z");
            WriteSession("mid1", "2026-06-02T09:00:00Z");

            SessionRecordPage page = List();

            Assert.AreEqual(3, page.Items.Count);
            Assert.AreEqual(3, page.TotalCount);
            Assert.AreEqual("new1", page.Items[0].SessionId);
            Assert.AreEqual("mid1", page.Items[1].SessionId);
            Assert.AreEqual("old1", page.Items[2].SessionId);
            Assert.AreEqual(null, page.NextCursor);

            SessionRecordSummary first = page.Items[0];

            Assert.AreEqual("drill_01", first.ScenarioId);
            Assert.AreEqual(2, first.ScenarioRevision);
            Assert.AreEqual("2026-06-03T09:00:00Z", first.Timestamp);
            Assert.AreEqual("Completed", first.Outcome);
            Assert.AreEqual("EXIT-B", first.ExitReached);
            Assert.AreEqual(58.4f, first.CompletionTimeSec);
            Assert.AreEqual(0.82f, first.PathEfficiency);
            Assert.AreEqual(RecordIntegrity.Verified, first.Integrity);
        }

        [Test]
        public void List_ShowsIntegrityOfEachRecord()
        {
            WriteSession("ok1", "2026-06-05T10:00:00Z");
            WriteSession(
                "nosum", "2026-06-04T10:00:00Z", sidecar: false);

            string changed = WriteSession(
                "changed", "2026-06-03T10:00:00Z");
            File.AppendAllText(changed, " ");

            File.WriteAllText(
                Path.Combine(_sessions, "broken.json"), "{ not json");

            SessionRecordPage page = List();

            Assert.AreEqual(4, page.Items.Count);

            Assert.AreEqual(
                RecordIntegrity.Verified, page.Items[0].Integrity);
            Assert.AreEqual(
                RecordIntegrity.NoChecksum, page.Items[1].Integrity);
            Assert.AreEqual(
                RecordIntegrity.Mismatch, page.Items[2].Integrity);

            // Unreadable has no timestamp, so it is listed last.
            Assert.AreEqual("broken", page.Items[3].SessionId);
            Assert.AreEqual(
                RecordIntegrity.Unreadable, page.Items[3].Integrity);

            Assert.IsTrue(page.Items[0].CanExport);
            Assert.IsTrue(page.Items[1].CanExport);
            Assert.IsFalse(page.Items[2].CanExport);
            Assert.IsFalse(page.Items[3].CanExport);
        }

        [Test]
        public void List_NullPathEfficiency_IsMinusOne()
        {
            WriteSession("a1", efficiency: "null");

            Assert.AreEqual(-1f, List().Items[0].PathEfficiency);
        }

        [Test]
        public void List_FiltersByScenario()
        {
            WriteSession("a1", scenarioId: "drill_01");
            WriteSession("b2", scenarioId: "drill_02");
            WriteSession("c3", scenarioId: "drill_01");

            SessionRecordPage page = List("drill_01");

            Assert.AreEqual(2, page.TotalCount);

            foreach (SessionRecordSummary s in page.Items)
                Assert.AreEqual("drill_01", s.ScenarioId);
        }

        [Test]
        public void List_PagesWithCursor()
        {
            for (int i = 1; i <= 5; i++)
            {
                WriteSession(
                    "s" + i,
                    "2026-06-0" + i + "T10:00:00Z");
            }

            SessionRecordPage p1 = List(limit: 2);

            Assert.AreEqual(2, p1.Items.Count);
            Assert.AreEqual(5, p1.TotalCount);
            Assert.AreEqual("s5", p1.Items[0].SessionId);
            Assert.AreEqual("s4", p1.Items[1].SessionId);
            Assert.AreEqual("2", p1.NextCursor);

            SessionRecordPage p2 = List(limit: 2, cursor: p1.NextCursor);

            Assert.AreEqual("s3", p2.Items[0].SessionId);
            Assert.AreEqual("s2", p2.Items[1].SessionId);
            Assert.AreEqual("4", p2.NextCursor);

            SessionRecordPage p3 = List(limit: 2, cursor: p2.NextCursor);

            Assert.AreEqual(1, p3.Items.Count);
            Assert.AreEqual("s1", p3.Items[0].SessionId);
            Assert.AreEqual(null, p3.NextCursor);
        }

        [Test]
        public void List_IgnoresFilesThatAreNotRecords()
        {
            WriteSession("a1");

            File.WriteAllText(
                Path.Combine(_sessions, "notes.txt"), "hello");
            File.WriteAllText(
                Path.Combine(_sessions, "has space.json"), "{}");

            SessionRecordPage page = List();

            Assert.AreEqual(1, page.Items.Count);
            Assert.AreEqual("a1", page.Items[0].SessionId);
        }

        [Test]
        public void List_NoSessionsFolder_ReturnsAnEmptyPage()
        {
            Directory.Delete(_sessions, true);

            SessionRecordPage page = List();

            Assert.AreEqual(0, page.Items.Count);
            Assert.AreEqual(0, page.TotalCount);
            Assert.AreEqual(null, page.NextCursor);
        }

        [Test]
        public void List_NeverChangesARecord()
        {
            string path = WriteSession("a1");
            byte[] before = File.ReadAllBytes(path);

            List();

            Assert.AreEqual(
                Convert.ToBase64String(before),
                Convert.ToBase64String(File.ReadAllBytes(path)));
        }

        // ---------------- rules ----------------

        [Test]
        public void List_Participant_IsRefused_BR05()
        {
            WriteSession("a1");
            _researcher.Researcher = false;

            Assert.Throws<UnauthorizedAccessException>(() => List());
        }

        [Test]
        public void List_InvalidArguments_AreRefused()
        {
            Assert.Throws<ArgumentException>(() => List(limit: 0));
            Assert.Throws<ArgumentException>(() => List(limit: 101));
            Assert.Throws<ArgumentException>(
                () => List(cursor: "abc"));
            Assert.Throws<ArgumentException>(
                () => List(cursor: "-1"));
            Assert.Throws<ArgumentException>(
                () => List(scenarioId: "../x"));
        }

        // ---------------- LoadVerified (used by export) ----------------

        [Test]
        public void LoadVerified_ReturnsBytesAndData()
        {
            string path = WriteSession("a1");

            LoadedSessionRecord loaded = _repository.LoadVerified("a1");

            Assert.AreEqual("a1", loaded.Id);
            Assert.IsTrue(loaded.HasSidecar);
            Assert.AreEqual("drill_01", loaded.Data.scenarioId);
            Assert.AreEqual(
                Convert.ToBase64String(File.ReadAllBytes(path)),
                Convert.ToBase64String(loaded.Bytes));
        }

        [Test]
        public void LoadVerified_MissingRecord_Throws()
        {
            Assert.Throws<FileNotFoundException>(
                () => _repository.LoadVerified("nope"));
        }

        [Test]
        public void LoadVerified_ChangedRecord_Throws()
        {
            File.AppendAllText(WriteSession("a1"), " ");

            Assert.Throws<InvalidDataException>(
                () => _repository.LoadVerified("a1"));
        }
    }
}
