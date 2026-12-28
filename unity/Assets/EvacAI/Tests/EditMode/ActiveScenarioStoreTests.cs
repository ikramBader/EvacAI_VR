using System;
using System.IO;
using NUnit.Framework;
using EvacAI.Core;
using EvacAI.Scenario;

namespace EvacAI.Tests.EditMode
{
    public class ActiveScenarioStoreTests
    {
        private sealed class MemoryReader : IScenarioReader
        {
            public System.Collections.Generic.IReadOnlyList<string> ListScenarioIds() => new[] { "memory" };

            public Core.Scenario LoadScenario(string id,
                System.Collections.Generic.IEnumerable<string> slots)
                => new Core.Scenario { scenarioId = id, timeLimitSec = 30 };
        }

        [Test]
        public void SelectionUsesOnlyReaderAndKeepsAuthorization()
        {
            var store = new ActiveScenarioStore(new MemoryReader(), _simulation);
            Assert.Throws<UnauthorizedAccessException>(() => store.Select("memory", _slots, null));
            Assert.IsNull(store.ActiveScenarioId);
            CollectionAssert.AreEqual(new[] { "memory" }, store.ListScenarios(_auth));
            store.Select("memory", _slots, _auth);
            Assert.AreEqual("memory", store.GetActiveScenario(_slots).scenarioId);
        }

        private string _directory;

        private ScenarioRepository _repository;

        private ActiveScenarioStore _store;

        private FakeAuth _auth;

        private FakeSimulation _simulation;

        private readonly string[] _slots =
        {
            "OBS-1",
            "OBS-2"
        };

        private class FakeAuth : IAuthService
        {
            public bool IsResearcherAuthenticated
            {
                get;
                set;
            } = true;

            public UserRole CurrentRole =>
                IsResearcherAuthenticated
                ? UserRole.Researcher
                : UserRole.Participant;

            public int LockoutRemainingSeconds => 0;

            public bool TryLoginWithPin(string pin)
            {
                return IsResearcherAuthenticated;
            }

            public bool HasPermission(
                Permission permission)
            {
                return IsResearcherAuthenticated;
            }

            public void Logout()
            {
                IsResearcherAuthenticated = false;
            }
        }

        private class FakeSimulation : ISimulation
        {
            public event Action<LogEvent> OnEvent
            {
                add { }
                remove { }
            }

            public bool IsRunning
            {
                get;
                set;
            }

            public void Run(ScenarioData scenario)
            {
                IsRunning = true;
            }

            public void Stop()
            {
                IsRunning = false;
            }

            public SessionSummary BuildSummary()
            {
                return new SessionSummary();
            }
        }

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid().ToString("N"));

            _repository =
                new ScenarioRepository(_directory);

            _auth = new FakeAuth();

            _simulation = new FakeSimulation();

            _store = new ActiveScenarioStore(
                _repository,
                _simulation);

            CreateScenario("scenario_01");

            CreateScenario("scenario_02");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        private void CreateScenario(string id)
        {
            _repository.Create(
                new Core.Scenario
                {
                    scenarioId = id,

                    enabledObstacles =
                        new[] { "OBS-1" },

                    informationCue =
                        "Exit B blocked",

                    timeLimitSec = 120
                },
                _slots,
                _auth,
                _simulation);
        }

        private Core.Scenario Select(string id)
        {
            return _store.Select(
                id,
                _slots,
                _auth);
        }

        [Test]
        public void Initially_NoActiveScenario()
        {
            Assert.IsNull(
                _store.ActiveScenarioId);

            Assert.IsNull(
                _store.GetActiveScenario(_slots));
        }

        [Test]
        public void Researcher_CanListSavedScenarios()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    "scenario_01",
                    "scenario_02"
                },
                _store.ListScenarios(_auth));
        }

        [Test]
        public void Researcher_CanSelectSavedScenario()
        {
            Select("scenario_01");

            Assert.AreEqual(
                "scenario_01",
                _store.ActiveScenarioId);
        }

        [Test]
        public void Researcher_CanChangeSelection()
        {
            Select("scenario_01");

            Select("scenario_02");

            Assert.AreEqual(
                "scenario_02",
                _store.ActiveScenarioId);
        }

        [Test]
        public void Participant_CannotSelectScenario()
        {
            _auth.IsResearcherAuthenticated = false;

            Assert.Throws<UnauthorizedAccessException>(
                () => Select("scenario_01"));
        }

        [Test]
        public void Participant_CannotListScenarios()
        {
            _auth.IsResearcherAuthenticated = false;

            Assert.Throws<UnauthorizedAccessException>(
                () => _store.ListScenarios(_auth));
        }

        [Test]
        public void ActiveSession_BlocksSelection()
        {
            Select("scenario_01");

            _simulation.IsRunning = true;

            Assert.Throws<InvalidOperationException>(
                () => Select("scenario_02"));

            Assert.AreEqual(
                "scenario_01",
                _store.ActiveScenarioId);
        }

        [Test]
        public void MissingScenario_IsRejected()
        {
            Select("scenario_01");

            Assert.Throws<FileNotFoundException>(
                () => Select("missing"));

            Assert.AreEqual(
                "scenario_01",
                _store.ActiveScenarioId);
        }

        [Test]
        public void InvalidScenarioId_IsRejected()
        {
            Assert.Throws<InvalidDataException>(
                () => Select("../invalid"));
        }

        [Test]
        public void ValidScenario_IsSelectable()
        {
            Assert.IsTrue(
                _store.IsSelectable(
                    "scenario_01",
                    _slots,
                    _auth));
        }

        [Test]
        public void MissingScenario_IsNotSelectable()
        {
            Assert.IsFalse(
                _store.IsSelectable(
                    "missing",
                    _slots,
                    _auth));
        }

        [Test]
        public void ActiveSession_MakesScenarioNotSelectable()
        {
            _simulation.IsRunning = true;

            Assert.IsFalse(
                _store.IsSelectable(
                    "scenario_01",
                    _slots,
                    _auth));
        }

        [Test]
        public void InvalidSavedScenario_IsNotSelectable()
        {
            File.WriteAllText(
                Path.Combine(
                    _directory,
                    "invalid.json"),
                "{}");

            Assert.IsFalse(
                _store.IsSelectable(
                    "invalid",
                    _slots,
                    _auth));
        }

        [Test]
        public void Selection_DoesNotChangeRevision()
        {
            var selected = Select("scenario_01");

            Assert.AreEqual(
                1,
                selected.revision);

            Assert.AreEqual(
                1,
                _repository.LoadScenario(
                    "scenario_01",
                    _slots).revision);
        }

        [Test]
        public void Participant_CanReadSelectedScenario()
        {
            Select("scenario_01");

            _auth.Logout();

            var scenario =
                _store.GetActiveScenario(_slots);

            Assert.AreEqual(
                "scenario_01",
                scenario.scenarioId);
        }

        [Test]
        public void EndedSession_AllowsSelection()
        {
            Select("scenario_01");

            _simulation.IsRunning = true;

            _simulation.Stop();

            Select("scenario_02");

            Assert.AreEqual(
                "scenario_02",
                _store.ActiveScenarioId);
        }
    }
}