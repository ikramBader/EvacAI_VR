using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using EvacAI.Core;
using EvacAI.Facade;
using EvacAI.Scenario;

namespace EvacAI.Tests.EditMode
{
    public class FacadeServiceTests
    {
        private string _directory;
        private FakeAuth _auth;
        private FakeSimulation _simulation;
        private FakeEnvironment _environment;
        private FakeLogger _logger;
        private FacadeService _service;

        // ---------------- fakes ----------------

        internal sealed class FakeAuth : IAuthService
        {
            public const string ValidPin = "123456";

            private bool _researcher;
            private int _failures;
            private int _lockRemaining;

            public int AttemptsReceived { get; private set; }

            public UserRole CurrentRole
            {
                get
                {
                    return _researcher
                        ? UserRole.Researcher
                        : UserRole.Participant;
                }
            }

            public bool IsResearcherAuthenticated
            {
                get { return _researcher; }
            }

            public int LockoutRemainingSeconds
            {
                get { return _lockRemaining; }
            }

            public bool TryLoginWithPin(string pin)
            {
                _researcher = false;

                if (_lockRemaining > 0)
                    return false;

                AttemptsReceived++;

                if (pin == ValidPin)
                {
                    _failures = 0;
                    _researcher = true;
                    return true;
                }

                _failures++;

                if (_failures >= 5)
                    _lockRemaining = 30;

                return false;
            }

            public bool HasPermission(Permission permission)
            {
                switch (permission)
                {
                    case Permission.RunSession:
                    case Permission.ViewSummary:
                        return true;

                    case Permission.LoadScenario:
                    case Permission.EditScenario:
                    case Permission.ExportData:
                        return _researcher;

                    default:
                        return false;
                }
            }

            public void Logout()
            {
                _researcher = false;
            }
        }

        internal sealed class FakeSimulation : ISimulation
        {
            public event Action<LogEvent> OnEvent;

            public bool IsRunning { get; private set; }

            public ScenarioData LastScenario { get; private set; }

            public int Subscribers
            {
                get
                {
                    return OnEvent == null
                        ? 0
                        : OnEvent.GetInvocationList().Length;
                }
            }

            public void Run(ScenarioData scenario)
            {
                LastScenario = scenario;
                IsRunning = true;

                Emit(new LogEvent(
                    0f,
                    EvacAI.Core.EventType.SessionStart,
                    "system",
                    scenario.Id));
            }

            public void Stop()
            {
                if (!IsRunning)
                    return;

                IsRunning = false;

                Emit(new LogEvent(
                    1f,
                    EvacAI.Core.EventType.SessionEnd,
                    "system",
                    "evacuated=5"));
            }

            public SessionSummary BuildSummary()
            {
                return new SessionSummary
                {
                    ScenarioId =
                        LastScenario == null
                            ? null
                            : LastScenario.Id,
                    DurationSeconds = 1f,
                    AgentsTotal = 20,
                    AgentsEvacuated = 5
                };
            }

            private void Emit(LogEvent e)
            {
                Action<LogEvent> handler = OnEvent;

                if (handler != null)
                    handler(e);
            }
        }

        internal sealed class FakeEnvironment : ISessionEnvironment
        {
            public Core.Scenario Applied { get; private set; }

            public IReadOnlyCollection<string> ObstacleSlotIds
            {
                get { return new[] { "OBS-1", "OBS-2" }; }
            }

            public void ApplyScenario(Core.Scenario scenario)
            {
                Applied = scenario;
            }
        }

        internal sealed class FakeLogger : IEventLogger
        {
            public bool ThrowOnBegin;
            public bool ThrowOnEnd;

            public string BeganScenario { get; private set; }
            public string BeganUser { get; private set; }
            public bool Ended { get; private set; }
            public bool Disposed { get; private set; }

            public List<LogEvent> Events = new List<LogEvent>();

            public string BeginSession(
                string scenarioId, string userId)
            {
                if (ThrowOnBegin)
                    throw new IOException("disk full");

                BeganScenario = scenarioId;
                BeganUser = userId;

                return "SESSION-1";
            }

            public void Log(LogEvent e)
            {
                Events.Add(e);
            }

            public void EndSession(SessionSummary summary)
            {
                if (ThrowOnEnd)
                    throw new IOException("disk full");

                Ended = true;
            }

            public void Dispose()
            {
                Disposed = true;
            }
        }

        // ---------------- setup ----------------

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(
                Path.GetTempPath(),
                "evacai-facade-" + Guid.NewGuid().ToString("N"));

            _auth = new FakeAuth();
            _simulation = new FakeSimulation();
            _environment = new FakeEnvironment();
            _logger = new FakeLogger();

            _service = new FacadeService(
                _auth,
                new ScenarioRepository(_directory),
                _simulation,
                _environment,
                () => _logger);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, true);
        }

        private static Core.Scenario NewScenario(
            string id = "drill_01")
        {
            return new Core.Scenario
            {
                scenarioId = id,
                enabledObstacles = new[] { "OBS-1" },
                informationCue = "Exit B blocked",
                timeLimitSec = 120
            };
        }

        private void LoginResearcher()
        {
            Assert.IsTrue(
                _service.Login(FakeAuth.ValidPin).IsSuccess);
        }

        private void PrepareActiveScenario(string id = "drill_01")
        {
            LoginResearcher();

            Assert.IsTrue(
                _service.CreateScenario(NewScenario(id)).IsSuccess);

            Assert.IsTrue(_service.SelectScenario(id).IsSuccess);

            _service.Logout();
        }

        // ---------------- login (FR-42 to FR-45) ----------------

        [Test]
        public void Login_CorrectPin_ReturnsResearcher()
        {
            var result = _service.Login(FakeAuth.ValidPin);

            Assert.AreEqual(FacadeStatus.Ok, result.Status);
            Assert.AreEqual(UserRole.Researcher, result.Value);
            Assert.IsTrue(_service.IsResearcherAuthenticated);
        }

        [Test]
        public void Login_WrongPin_Returns401AndStaysGuest()
        {
            var result = _service.Login("000000");

            Assert.AreEqual(FacadeStatus.Unauthorized, result.Status);
            Assert.AreEqual(FacadeErrorCode.InvalidPin, result.Code);
            Assert.IsFalse(_service.IsResearcherAuthenticated);
        }

        [Test]
        public void Login_FiveWrongPins_Returns423WithRetryAfter()
        {
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(
                    FacadeStatus.Unauthorized,
                    _service.Login("000000").Status);
            }

            var fifth = _service.Login("000000");

            Assert.AreEqual(FacadeStatus.Locked, fifth.Status);
            Assert.AreEqual(FacadeErrorCode.PinLocked, fifth.Code);
            Assert.AreEqual(30, fifth.RetryAfterSec);

            // Even the correct PIN is refused, and M4 is not asked.
            var sixth = _service.Login(FakeAuth.ValidPin);

            Assert.AreEqual(FacadeStatus.Locked, sixth.Status);
            Assert.AreEqual(5, _auth.AttemptsReceived);
        }

        [Test]
        public void Login_MalformedPin_Returns400AndIsNotCounted()
        {
            Assert.AreEqual(
                FacadeStatus.Malformed, _service.Login("").Status);

            Assert.AreEqual(
                FacadeStatus.Malformed, _service.Login(null).Status);

            Assert.AreEqual(
                FacadeStatus.Malformed, _service.Login("12ab").Status);

            Assert.AreEqual(
                FacadeStatus.Malformed,
                _service.Login("1234567890123").Status);

            Assert.AreEqual(0, _auth.AttemptsReceived);
        }

        [Test]
        public void Logout_ReturnsToGuest()
        {
            LoginResearcher();

            var result = _service.Logout();

            Assert.AreEqual(FacadeStatus.NoContent, result.Status);
            Assert.IsFalse(_service.IsResearcherAuthenticated);
            Assert.AreEqual(UserRole.Participant, _service.CurrentRole);
        }

        // ---------------- RBAC (NFR-08, FR-45) ----------------

        [Test]
        public void Participant_CannotUseResearcherFunctions()
        {
            var create = _service.CreateScenario(NewScenario());
            var configure = _service.ConfigureScenario(
                "drill_01", null, "x", null);
            var select = _service.SelectScenario("drill_01");
            var list = _service.ListScenarios();

            foreach (FacadeResult r in
                     new FacadeResult[]
                     { create, configure, select, list })
            {
                Assert.AreEqual(FacadeStatus.Forbidden, r.Status);
                Assert.AreEqual(
                    FacadeErrorCode.RoleNotPermitted, r.Code);
            }
        }

        [Test]
        public void Participant_CanReadSummaryPermissionButNotBeforeASession()
        {
            var result = _service.GetLastSummary();

            Assert.AreEqual(FacadeStatus.Conflict, result.Status);
        }

        // ---------------- scenarios (FR-10, 11, 46, 47) ----------------

        [Test]
        public void Router_PatchingOnlyCuePreservesTimeAndObstacles()
        {
            LoginResearcher();
            var original = _service.CreateScenario(NewScenario()).Value;
            const string path = "/api/v1/scenarios/drill_01";
            Assert.True(Router.Dispatch(_service, "PATCH", path,
                "{\"informationCue\":\"Exit A blocked\"}").IsSuccess);
            var updated = (EvacAI.Core.Scenario)Router.Dispatch(_service, "GET", path, null).Data;
            Assert.AreEqual("Exit A blocked", updated.informationCue);
            Assert.AreEqual(2, updated.revision);
            Assert.AreEqual(original.timeLimitSec, updated.timeLimitSec);
            CollectionAssert.AreEqual(original.enabledObstacles, updated.enabledObstacles);
        }

        [Test]
        public void Researcher_CreateConfigureSelect_Works()
        {
            LoginResearcher();

            var created = _service.CreateScenario(NewScenario());

            Assert.AreEqual(FacadeStatus.Created, created.Status);
            Assert.AreEqual(1, created.Value.revision);

            var configured = _service.ConfigureScenario(
                "drill_01", null, "Exit A blocked", 90);

            Assert.AreEqual(FacadeStatus.Ok, configured.Status);
            Assert.AreEqual(2, configured.Value.revision);
            Assert.AreEqual("Exit A blocked",
                configured.Value.informationCue);

            var selected = _service.SelectScenario("drill_01");

            Assert.AreEqual(FacadeStatus.Ok, selected.Status);
            Assert.AreEqual("drill_01", _service.ActiveScenarioId);

            var list = _service.ListScenarios();

            Assert.IsTrue(list.IsSuccess);
            Assert.AreEqual(1, list.Value.Count);
        }

        [Test]
        public void CreateScenario_Duplicate_Returns409()
        {
            LoginResearcher();
            _service.CreateScenario(NewScenario());

            var again = _service.CreateScenario(NewScenario());

            Assert.AreEqual(FacadeStatus.Conflict, again.Status);
            Assert.AreEqual(FacadeErrorCode.StateConflict, again.Code);
        }

        [Test]
        public void CreateScenario_UnknownObstacle_Returns422()
        {
            LoginResearcher();

            var bad = NewScenario();
            bad.enabledObstacles = new[] { "OBS-9" };

            var result = _service.CreateScenario(bad);

            Assert.AreEqual(FacadeStatus.Invalid, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.ValidationFailed, result.Code);
        }

        [Test]
        public void CreateScenario_Null_Returns400()
        {
            LoginResearcher();

            Assert.AreEqual(
                FacadeStatus.Malformed,
                _service.CreateScenario(null).Status);
        }

        [Test]
        public void SelectScenario_Unknown_Returns422()
        {
            LoginResearcher();

            Assert.AreEqual(
                FacadeStatus.NotFound,
                _service.SelectScenario("missing").Status);
        }

        [Test]
        public void SelectScenario_BadId_Returns400()
        {
            LoginResearcher();

            Assert.AreEqual(
                FacadeStatus.Malformed,
                _service.SelectScenario("../secret").Status);
        }

        [Test]
        public void GetActiveScenario_NoneSelected_Returns404()
        {
            var result = _service.GetActiveScenario();

            Assert.AreEqual(FacadeStatus.NotFound, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.NoActiveScenario, result.Code);
        }

        // ---------------- sessions (FR-12 to FR-17) ----------------

        [Test]
        public void StartSession_WithoutActiveScenario_Returns409()
        {
            var result = _service.StartSession();

            Assert.AreEqual(FacadeStatus.Conflict, result.Status);
            Assert.AreEqual(
                FacadeErrorCode.NoActiveScenario, result.Code);
            Assert.IsFalse(_simulation.IsRunning);
        }

        [Test]
        public void StartSession_Participant_RunsTheActiveScenario()
        {
            PrepareActiveScenario();

            var result = _service.StartSession();

            Assert.AreEqual(FacadeStatus.Created, result.Status);
            Assert.AreEqual("SESSION-1", result.Value.SessionId);
            Assert.AreEqual("drill_01", result.Value.ScenarioId);
            Assert.AreEqual(1, result.Value.ScenarioRevision);
            Assert.AreEqual(120, result.Value.TimeLimitSec);

            Assert.IsTrue(_simulation.IsRunning);
            Assert.AreEqual("drill_01", _simulation.LastScenario.Id);
            Assert.AreEqual(
                120f, _simulation.LastScenario.TimeLimitSeconds);

            // FR-13: the scenario's obstacles are applied.
            Assert.AreEqual("drill_01", _environment.Applied.scenarioId);

            // Anonymous role label only (NFR-09).
            Assert.AreEqual("drill_01", _logger.BeganScenario);
            Assert.AreEqual("guest", _logger.BeganUser);

            // SessionStart was logged.
            Assert.AreEqual(1, _logger.Events.Count);
        }

        [Test]
        public void StartSession_WhileRunning_Returns409()
        {
            PrepareActiveScenario();
            _service.StartSession();

            var second = _service.StartSession();

            Assert.AreEqual(FacadeStatus.Conflict, second.Status);
            Assert.AreEqual(
                FacadeErrorCode.SessionInProgress, second.Code);
        }

        [Test]
        public void ConfigIsLockedWhileSessionRuns_FR16()
        {
            PrepareActiveScenario();
            _service.StartSession();
            LoginResearcher();

            var create = _service.CreateScenario(NewScenario("other"));
            var configure = _service.ConfigureScenario(
                "drill_01", null, "changed", null);
            var select = _service.SelectScenario("drill_01");

            foreach (FacadeResult r in
                     new FacadeResult[] { create, configure, select })
            {
                Assert.AreEqual(FacadeStatus.Conflict, r.Status);
                Assert.AreEqual(
                    FacadeErrorCode.SessionInProgress, r.Code);
            }
        }

        [Test]
        public void SessionEnd_StoresSummary_UnlocksConfig_EndsLogger()
        {
            PrepareActiveScenario();
            _service.StartSession();

            Assert.AreEqual(
                FacadeStatus.Conflict,
                _service.GetLastSummary().Status);

            _simulation.Stop();

            var summary = _service.GetLastSummary();

            Assert.AreEqual(FacadeStatus.Ok, summary.Status);
            Assert.AreEqual("drill_01", summary.Value.ScenarioId);
            Assert.IsTrue(_logger.Ended);
            Assert.AreEqual(0, _simulation.Subscribers);

            LoginResearcher();

            Assert.IsTrue(
                _service.ConfigureScenario(
                    "drill_01", null, "after", null).IsSuccess);
        }

        [Test]
        public void SessionEnd_WhenSaveFails_SummaryIsStillAvailable_NFR11()
        {
            PrepareActiveScenario();
            _service.StartSession();
            _logger.ThrowOnEnd = true;

            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("Session record could not be saved"));
            _simulation.Stop();

            Assert.IsTrue(_service.GetLastSummary().IsSuccess);
            Assert.AreEqual(0, _simulation.Subscribers);
        }

        [Test]
        public void StartSession_WhenLoggerFails_Returns500AndCleansUp()
        {
            PrepareActiveScenario();
            _logger.ThrowOnBegin = true;

            var result = _service.StartSession();

            Assert.AreEqual(FacadeStatus.Internal, result.Status);
            Assert.IsFalse(_simulation.IsRunning);
            Assert.AreEqual(0, _simulation.Subscribers);
            Assert.IsTrue(_logger.Disposed);
        }

        [Test]
        public void StopSession_WhenNothingRuns_Returns409()
        {
            Assert.AreEqual(
                FacadeStatus.Conflict,
                _service.StopSession().Status);
        }

        [Test]
        public void StopSession_EndsTheRunningSession()
        {
            PrepareActiveScenario();
            _service.StartSession();

            var result = _service.StopSession();

            Assert.AreEqual(FacadeStatus.NoContent, result.Status);
            Assert.IsFalse(_simulation.IsRunning);
        }

        // ---------------- ErrorMapper ----------------

        [Test]
        public void ErrorMapper_MapsExceptionsToStatusCodes()
        {
            Assert.AreEqual(
                FacadeStatus.Forbidden,
                ErrorMapper.Map(
                    new UnauthorizedAccessException()).Status);

            Assert.AreEqual(
                FacadeStatus.NotFound,
                ErrorMapper.Map(
                    new FileNotFoundException()).Status);

            Assert.AreEqual(
                FacadeStatus.Invalid,
                ErrorMapper.Map(
                    new InvalidDataException("x")).Status);

            Assert.AreEqual(
                FacadeStatus.Invalid,
                ErrorMapper.Map(
                    new ArgumentNullException("x")).Status);

            Assert.AreEqual(
                FacadeStatus.Conflict,
                ErrorMapper.Map(
                    new InvalidOperationException("x")).Status);
        }

        [Test]
        public void ErrorMapper_UnexpectedException_DoesNotLeakDetails()
        {
            var result = ErrorMapper.Map(new Exception("secret path"));

            Assert.AreEqual(FacadeStatus.Internal, result.Status);
            Assert.IsFalse(result.Message.Contains("secret"));
        }
    }
}
