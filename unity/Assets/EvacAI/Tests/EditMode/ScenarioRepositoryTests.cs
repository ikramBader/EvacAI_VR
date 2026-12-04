using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using EvacAI.Core;
using EvacAI.Scenario;

namespace EvacAI.Tests.EditMode
{
    public class ScenarioRepositoryTests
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
            public event Action<LogEvent> OnEvent;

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
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        private Core.Scenario ValidScenario()
        {
            return new Core.Scenario
            {
                schemaVersion = "1.0",
                scenarioId = "office_test_01",
                revision = 1,
                enabledObstacles =
                    new[] { "OBS-2" },
                informationCue = "Exit B blocked",
                timeLimitSec = 120
            };
        }

        private Core.Scenario Create(
            Core.Scenario scenario)
        {
            return _repository.Create(
                scenario,
                _slots,
                _auth,
                _simulation);
        }

        [Test]
        public void ValidScenario_IsSavedAsJson()
        {
            Create(ValidScenario());

            string path = Path.Combine(
                _directory,
                "office_test_01.json");

            Assert.IsTrue(File.Exists(path));

            var saved =
                JsonUtility.FromJson<Core.Scenario>(
                    File.ReadAllText(path));

            Assert.AreEqual(
                "1.0", saved.schemaVersion);

            Assert.AreEqual(
                "office_test_01", saved.scenarioId);

            Assert.AreEqual(1, saved.revision);

            CollectionAssert.AreEqual(
                new[] { "OBS-2" },
                saved.enabledObstacles);

            Assert.AreEqual(
                "Exit B blocked",
                saved.informationCue);

            Assert.AreEqual(
                120, saved.timeLimitSec);
        }

        [Test]
        public void NewScenario_StartsAtRevisionOne()
        {
            var scenario = ValidScenario();

            scenario.revision = 5;

            var created = Create(scenario);

            Assert.AreEqual(1, created.revision);
        }

        [Test]
        public void DuplicateScenario_IsRejected()
        {
            Create(ValidScenario());

            Assert.Throws<InvalidOperationException>(
                () => Create(ValidScenario()));
        }

        [Test]
        public void Participant_CannotCreateScenario()
        {
            _auth.IsResearcherAuthenticated = false;

            Assert.Throws<UnauthorizedAccessException>(
                () => Create(ValidScenario()));
        }

        [Test]
        public void ActiveSession_BlocksCreation()
        {
            _simulation.IsRunning = true;

            Assert.Throws<InvalidOperationException>(
                () => Create(ValidScenario()));
        }

        [Test]
        public void InvalidScenarioId_IsRejected()
        {
            var scenario = ValidScenario();

            scenario.scenarioId = "../invalid";

            Assert.Throws<InvalidDataException>(
                () => Create(scenario));
        }

        [Test]
        public void UnknownObstacle_IsRejected()
        {
            var scenario = ValidScenario();

            scenario.enabledObstacles =
                new[] { "UNKNOWN" };

            Assert.Throws<InvalidDataException>(
                () => Create(scenario));
        }

        [Test]
        public void DuplicateObstacle_IsRejected()
        {
            var scenario = ValidScenario();

            scenario.enabledObstacles =
                new[] { "OBS-2", "OBS-2" };

            Assert.Throws<InvalidDataException>(
                () => Create(scenario));
        }

        [Test]
        public void LongInformationCue_IsRejected()
        {
            var scenario = ValidScenario();

            scenario.informationCue =
                new string('A', 121);

            Assert.Throws<InvalidDataException>(
                () => Create(scenario));
        }

        [Test]
        public void InvalidTimeLimit_IsRejected()
        {
            var scenario = ValidScenario();

            scenario.timeLimitSec = 0;

            Assert.Throws<InvalidDataException>(
                () => Create(scenario));
        }

        [Test]
        public void EmptyInformationCue_IsAccepted()
        {
            var scenario = ValidScenario();

            scenario.informationCue = "";

            Assert.DoesNotThrow(
                () => Create(scenario));
        }

        [Test]
        public void NoEnabledObstacles_IsAccepted()
        {
            var scenario = ValidScenario();

            scenario.enabledObstacles =
                new string[0];

            Assert.DoesNotThrow(
                () => Create(scenario));
        }
    }
}