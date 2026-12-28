using System;
using System.IO;
using NUnit.Framework;
using EvacAI.DataLogging;
using EvacAI.Facade;
using EvacAI.Scenario;

namespace EvacAI.Tests.EditMode
{
    public class FacadeExportTests
    {
        private string _root;
        private string _sessions;
        private string _exports;
        private FacadeService _service;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(
                Path.GetTempPath(),
                "evacai-facade-export-" +
                Guid.NewGuid().ToString("N"));

            _sessions = Path.Combine(_root, "sessions");
            _exports = Path.Combine(_root, "exports");

            Directory.CreateDirectory(_sessions);

            _service = new FacadeService(
                new FacadeServiceTests.FakeAuth(),
                new ScenarioRepository(
                    Path.Combine(_root, "scenarios")),
                new FacadeServiceTests.FakeSimulation(),
                new FacadeServiceTests.FakeEnvironment(),
                () => new FacadeServiceTests.FakeLogger());

            _service.Exporter = new ExportService(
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

        private void LoginResearcher()
        {
            Assert.IsTrue(
                _service.Login(
                    FacadeServiceTests.FakeAuth.ValidPin).IsSuccess);
        }

        private void WriteSession(string id, string sidecar = null)
        {
            File.WriteAllText(
                Path.Combine(_sessions, id + ".json"),
                "{\"schemaVersion\":\"1.0\",\"sessionId\":\"" + id +
                "\",\"scenarioId\":\"drill_01\"," +
                "\"outcome\":\"Aborted\",\"exitReached\":\"none\"}");

            if (sidecar != null)
            {
                File.WriteAllText(
                    Path.Combine(_sessions, id + ".sha256"), sidecar);
            }
        }

        [Test]
        public void Router_ProtectsRecordsAndListsCommittedExports()
        {
            _service.Records = new SessionRecordRepository(_sessions);
            WriteSession("s1");
            const string body = "{\"format\":\"CSV\",\"sessionIds\":[\"s1\"]}";
            Assert.AreEqual(EvacAI.Core.UserRole.Participant,
                Router.Dispatch(_service, "GET", "/api/v1/auth/session", null).Data);
            foreach (var route in new[] { "session-records", "session-records/s1", "exports", "scenarios/drill_01" })
                Assert.AreEqual(FacadeStatus.Forbidden,
                    Router.Dispatch(_service, "GET", "/api/v1/" + route, null).Status, route);
            Assert.AreEqual(FacadeStatus.Forbidden,
                Router.Dispatch(_service, "POST", "/api/v1/exports", body).Status);
            LoginResearcher();
            var filtered = Router.Dispatch(_service, "GET",
                "/api/v1/session-records?scenarioId=other&limit=1", null);
            Assert.AreEqual(0, ((SessionRecordPage)filtered.Data).Items.Count);
            Assert.True(Router.Dispatch(_service, "GET", "/api/v1/session-records", null).IsSuccess);
            var details = Router.Dispatch(_service, "GET", "/api/v1/session-records/s1", null);
            Assert.True(details.IsSuccess);
            Assert.AreEqual(64, details.ETag.Length);
            Assert.True(Router.Dispatch(_service, "POST", "/api/v1/exports", body).IsSuccess);
            var list = Router.Dispatch(_service, "GET", "/api/v1/exports", null);
            Assert.AreEqual(1, ((System.Collections.Generic.IReadOnlyList<ExportManifest>)list.Data).Count);
        }

        [Test]
        public void Participant_CannotExport_Returns403()
        {
            WriteSession("s1");

            var result = _service.ExportSessions(
                ExportFormat.Json, new[] { "s1" });

            Assert.AreEqual(FacadeStatus.Forbidden, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.RoleNotPermitted, result.Code);
            Assert.IsFalse(Directory.Exists(_exports));
        }

        [Test]
        public void Researcher_ExportsJson_Returns201()
        {
            WriteSession("s1");
            LoginResearcher();

            var result = _service.ExportSessions(
                ExportFormat.Json, new[] { "s1" });

            Assert.AreEqual(FacadeStatus.Created, result.Status);
            Assert.AreEqual(
                "exp-20260601T101500Z", result.Value.ExportId);
            Assert.AreEqual(1, result.Value.Files.Count);
        }

        [Test]
        public void UnknownSession_Returns404()
        {
            LoginResearcher();

            var result = _service.ExportSessions(
                ExportFormat.Json, new[] { "nope" });

            Assert.AreEqual(FacadeStatus.NotFound, result.Status);
        }

        [Test]
        public void TamperedRecord_Returns422()
        {
            WriteSession("s1", new string('0', 64));
            LoginResearcher();

            var result = _service.ExportSessions(
                ExportFormat.Json, new[] { "s1" });

            Assert.AreEqual(FacadeStatus.Invalid, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.ValidationFailed, result.Code);
        }

        [Test]
        public void NoSessionIds_Returns422()
        {
            LoginResearcher();

            var result = _service.ExportSessions(
                ExportFormat.Csv, new string[0]);

            Assert.AreEqual(FacadeStatus.Invalid, result.Status);
        }

        [Test]
        public void WriteFailure_Returns500_ExportWriteFailed()
        {
            WriteSession("s1");
            File.WriteAllText(_exports, "not a folder");
            LoginResearcher();

            var result = _service.ExportSessions(
                ExportFormat.Json, new[] { "s1" });

            Assert.AreEqual(FacadeStatus.Internal, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.ExportWriteFailed, result.Code);
        }
    }
}
