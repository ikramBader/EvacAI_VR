using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using EvacAI.Core;
using EvacAI.Scenario;

namespace EvacAI.Tests.EditMode
{
    public class ScenarioConfigurationTests
    {
        private string _directory;
        private ScenarioRepository _repository;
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

            _repository.Create(
                new Core.Scenario
                {
                    scenarioId = "test_scenario",
                    enabledObstacles =
                        new[] { "OBS-1" },
                    informationCue = "Original cue",
                    timeLimitSec = 120
                },
                _slots,
                _auth,
                _simulation);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        private Core.Scenario Configure(
            string[] obstacles = null,
            string cue = null,
            int? timeLimit = null)
        {
            return _repository.Configure(
                "test_scenario",
                obstacles,
                cue,
                timeLimit,
                _slots,
                _auth,
                _simulation);
        }

        private Core.Scenario ReadSavedScenario()
        {
            return JsonUtility
                .FromJson<Core.Scenario>(
                    File.ReadAllText(
                        Path.Combine(
                            _directory,
                            "test_scenario.json")));
        }

        [Test]
        public void Configuration_UpdatesObstacles()
        {
            Configure(
                obstacles: new[] { "OBS-2" });

            CollectionAssert.AreEqual(
                new[] { "OBS-2" },
                ReadSavedScenario().enabledObstacles);
        }

        [Test]
        public void Configuration_DisablesAllObstacles()
        {
            Configure(obstacles: new string[0]);

            Assert.AreEqual(
                0,
                ReadSavedScenario()
                    .enabledObstacles.Length);
        }

        [Test]
        public void Configuration_UpdatesCue()
        {
            Configure(cue: "Exit A blocked");

            Assert.AreEqual(
                "Exit A blocked",
                ReadSavedScenario().informationCue);
        }

        [Test]
        public void Configuration_ClearsCue()
        {
            Configure(cue: "");

            Assert.AreEqual(
                "",
                ReadSavedScenario().informationCue);
        }

        [Test]
        public void Configuration_UpdatesTimeLimit()
        {
            Configure(timeLimit: 180);

            Assert.AreEqual(
                180,
                ReadSavedScenario().timeLimitSec);
        }

        [Test]
        public void Configuration_IncrementsRevision()
        {
            Configure(cue: "Updated cue");

            Assert.AreEqual(
                2,
                ReadSavedScenario().revision);
        }

        [Test]
        public void MultipleChanges_IncrementRevision()
        {
            Configure(cue: "First change");

            Configure(cue: "Second change");

            Assert.AreEqual(
                3,
                ReadSavedScenario().revision);
        }

        [Test]
        public void Participant_CannotConfigure()
        {
            _auth.IsResearcherAuthenticated = false;

            Assert.Throws<UnauthorizedAccessException>(
                () => Configure(cue: "New cue"));
        }

        [Test]
        public void ActiveSession_LocksConfiguration()
        {
            _simulation.IsRunning = true;

            Assert.Throws<InvalidOperationException>(
                () => Configure(cue: "New cue"));

            Assert.AreEqual(
                1,
                ReadSavedScenario().revision);
        }

        [Test]
        public void EndedSession_UnlocksConfiguration()
        {
            _simulation.IsRunning = true;

            _simulation.Stop();

            Assert.DoesNotThrow(
                () => Configure(cue: "New cue"));
        }

        [Test]
        public void UnknownObstacle_IsRejected()
        {
            Assert.Throws<InvalidDataException>(
                () => Configure(
                    obstacles: new[] { "UNKNOWN" }));
        }

        [Test]
        public void DuplicateObstacle_IsRejected()
        {
            Assert.Throws<InvalidDataException>(
                () => Configure(
                    obstacles: new[]
                    {
                        "OBS-1",
                        "OBS-1"
                    }));
        }

        [Test]
        public void InvalidCue_IsRejected()
        {
            Assert.Throws<InvalidDataException>(
                () => Configure(
                    cue: new string('A', 121)));
        }

        [Test]
        public void InvalidTimeLimit_IsRejected()
        {
            Assert.Throws<InvalidDataException>(
                () => Configure(timeLimit: 0));
        }

        [Test]
        public void MissingScenario_IsRejected()
        {
            Assert.Throws<FileNotFoundException>(
                () => _repository.Configure(
                    "missing",
                    null,
                    "New cue",
                    null,
                    _slots,
                    _auth,
                    _simulation));
        }

        [Test]
        public void PartialUpdate_PreservesOtherFields()
        {
            Configure(cue: "Updated cue");

            var saved = ReadSavedScenario();

            Assert.AreEqual(
                "test_scenario",
                saved.scenarioId);

            Assert.AreEqual(
                120,
                saved.timeLimitSec);

            CollectionAssert.AreEqual(
                new[] { "OBS-1" },
                saved.enabledObstacles);
        }

        [Test]
        public void InvalidUpdate_PreservesSavedFile()
        {
            Assert.Throws<InvalidDataException>(
                () => Configure(timeLimit: 0));

            var saved = ReadSavedScenario();

            Assert.AreEqual(1, saved.revision);

            Assert.AreEqual(120, saved.timeLimitSec);
        }
    }
}