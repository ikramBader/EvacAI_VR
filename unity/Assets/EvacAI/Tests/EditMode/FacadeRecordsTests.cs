using System;
using System.IO;
using NUnit.Framework;
using EvacAI.DataLogging;
using EvacAI.Facade;
using EvacAI.Scenario;

namespace EvacAI.Tests.EditMode
{
    public class FacadeRecordsTests
    {
        private string _root;
        private string _sessions;
        private FacadeService _service;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(
                Path.GetTempPath(),
                "evacai-facade-records-" +
                Guid.NewGuid().ToString("N"));

            _sessions = Path.Combine(_root, "sessions");

            Directory.CreateDirectory(_sessions);

            _service = new FacadeService(
                new FacadeServiceTests.FakeAuth(),
                new ScenarioRepository(
                    Path.Combine(_root, "scenarios")),
                new FacadeServiceTests.FakeSimulation(),
                new FacadeServiceTests.FakeEnvironment(),
                () => new FacadeServiceTests.FakeLogger());

            _service.Records = new SessionRecordRepository(_sessions);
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

        private void WriteSession(string id)
        {
            File.WriteAllText(
                Path.Combine(_sessions, id + ".json"),
                "{\"schemaVersion\":\"1.0\",\"sessionId\":\"" + id +
                "\",\"scenarioId\":\"drill_01\"," +
                "\"timestamp\":\"2026-06-01T10:15:00Z\"," +
                "\"outcome\":\"Aborted\",\"exitReached\":\"none\"}");
        }

        [Test]
        public void Participant_CannotListRecords_Returns403()
        {
            WriteSession("s1");

            var result = _service.ListSessionRecords(null, 20, null);

            Assert.AreEqual(FacadeStatus.Forbidden, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.RoleNotPermitted, result.Code);
        }

        [Test]
        public void Researcher_ListsRecords_Returns200()
        {
            WriteSession("s1");
            WriteSession("s2");
            LoginResearcher();

            var result = _service.ListSessionRecords(null, 20, null);

            Assert.AreEqual(FacadeStatus.Ok, result.Status);
            Assert.AreEqual(2, result.Value.TotalCount);
        }

        [Test]
        public void InvalidLimit_Returns422()
        {
            LoginResearcher();

            var result = _service.ListSessionRecords(null, 0, null);

            Assert.AreEqual(FacadeStatus.Invalid, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.ValidationFailed, result.Code);
        }

        [Test]
        public void InvalidCursor_Returns422()
        {
            LoginResearcher();

            var result = _service.ListSessionRecords(null, 20, "abc");

            Assert.AreEqual(FacadeStatus.Invalid, result.Status);
        }

        [Test]
        public void NoSessionsYet_ReturnsAnEmptyPage()
        {
            Directory.Delete(_sessions, true);
            LoginResearcher();

            var result = _service.ListSessionRecords(null, 20, null);

            Assert.AreEqual(FacadeStatus.Ok, result.Status);
            Assert.AreEqual(0, result.Value.TotalCount);
        }
    }
}
