using System;
using System.Collections.Generic;
using EvacAI.Core;
using EvacAI.Scenario;

namespace EvacAI.Facade
{
    /// <summary>
    /// M6: the router behind the facade. Every call from the UI (M5)
    /// goes through here:
    ///   1. check the role (RBAC guard, NFR-08 / FR-45),
    ///   2. check the session state (config lock, BR-03 / FR-16),
    ///   3. validate the request shape,
    ///   4. call the domain module,
    ///   5. map exceptions to a status code (ErrorMapper).
    /// It is a plain C# class (no MonoBehaviour) so it can be tested
    /// in EditMode. EvacAIFacade is the thin Unity wrapper around it.
    /// </summary>
    public sealed partial class FacadeService
    {
        // Anonymous role labels only; no personal data (NFR-09).
        private const string GuestUser = "guest";
        private const string ResearcherUser = "researcher";

        private readonly IAuthService _auth;
        private readonly IScenarioRepository _repository;
        private readonly ActiveScenarioStore _activeStore;
        private readonly ISimulation _simulation;
        private readonly ISessionEnvironment _environment;
        private readonly Func<IEventLogger> _loggerFactory;

        private IEventLogger _logger;
        private string _user = GuestUser;
        private SessionSummary _last;

        public FacadeService(
            IAuthService auth,
            IScenarioRepository repository,
            ISimulation simulation,
            ISessionEnvironment environment,
            Func<IEventLogger> loggerFactory)
        {
            _auth = auth
                ?? throw new ArgumentNullException(nameof(auth));

            _repository = repository
                ?? throw new ArgumentNullException(nameof(repository));

            _simulation = simulation
                ?? throw new ArgumentNullException(nameof(simulation));

            _environment = environment
                ?? throw new ArgumentNullException(nameof(environment));

            _loggerFactory = loggerFactory
                ?? throw new ArgumentNullException(nameof(loggerFactory));

            _activeStore =
                new ActiveScenarioStore(repository, simulation);
        }

        public UserRole CurrentRole
        {
            get { return _auth.CurrentRole; }
        }

        public bool IsResearcherAuthenticated
        {
            get { return _auth.IsResearcherAuthenticated; }
        }

        public int LockoutRemainingSeconds
        {
            get { return _auth.LockoutRemainingSeconds; }
        }

        public bool IsSessionRunning
        {
            get { return _simulation.IsRunning; }
        }

        public string ActiveScenarioId
        {
            get { return _activeStore.ActiveScenarioId; }
        }

        // ------------------------------------------------------------
        // Authentication (IF-1, FR-42 to FR-45)
        // ------------------------------------------------------------

        public FacadeResult<UserRole> Login(string pin)
        {
            string error = RequestValidator.ValidatePin(pin);

            if (error != null)
            {
                return FacadeResult<UserRole>.Failed(
                    FacadeStatus.Malformed,
                    FacadeErrorCode.MalformedRequest,
                    error);
            }

            try
            {
                int wait = _auth.LockoutRemainingSeconds;

                if (wait > 0)
                    return PinLocked(wait);

                if (!_auth.TryLoginWithPin(pin))
                {
                    _user = GuestUser;

                    // The failed attempt may have triggered the lock.
                    wait = _auth.LockoutRemainingSeconds;

                    if (wait > 0)
                        return PinLocked(wait);

                    return FacadeResult<UserRole>.Failed(
                        FacadeStatus.Unauthorized,
                        FacadeErrorCode.InvalidPin,
                        "Access denied.");
                }

                _user = ResearcherUser;

                return FacadeResult<UserRole>.Success(
                    _auth.CurrentRole);
            }
            catch (Exception ex)
            {
                _user = GuestUser;

                return Fail<UserRole>(ErrorMapper.Map(ex));
            }
        }

        public FacadeResult Logout()
        {
            _last = null;
            _auth.Logout();
            _user = GuestUser;

            return FacadeResult.NoContent();
        }

        private static FacadeResult<UserRole> PinLocked(int wait)
        {
            return FacadeResult<UserRole>.Failed(
                FacadeStatus.Locked,
                FacadeErrorCode.PinLocked,
                "PIN entry is locked.",
                wait);
        }

        // ------------------------------------------------------------
        // Scenarios (IF-2, FR-10, FR-11, FR-46, FR-47)
        // ------------------------------------------------------------

        public FacadeResult<Core.Scenario> GetScenario(string id)
        {
            var denied = Require(Permission.LoadScenario);
            if (denied != null) return Fail<Core.Scenario>(denied);
            try
            {
                return FacadeResult<Core.Scenario>.Success(
                    _repository.LoadScenario(id, _environment.ObstacleSlotIds));
            }
            catch (Exception ex) { return Fail<Core.Scenario>(ErrorMapper.Map(ex)); }
        }

        public FacadeResult<IReadOnlyList<string>> ListScenarios()
        {
            FacadeResult denied = Require(Permission.LoadScenario);

            if (denied != null)
                return Fail<IReadOnlyList<string>>(denied);

            try
            {
                return FacadeResult<IReadOnlyList<string>>.Success(
                    _activeStore.ListScenarios(_auth));
            }
            catch (Exception ex)
            {
                return Fail<IReadOnlyList<string>>(
                    ErrorMapper.Map(ex));
            }
        }

        public FacadeResult<Core.Scenario> CreateScenario(
            Core.Scenario scenario)
        {
            FacadeResult blocked =
                Require(Permission.EditScenario)
                ?? EnsureNotRunning();

            if (blocked != null)
                return Fail<Core.Scenario>(blocked);

            if (scenario == null)
            {
                return FacadeResult<Core.Scenario>.Failed(
                    FacadeStatus.Malformed,
                    FacadeErrorCode.MalformedRequest,
                    "Scenario is required.");
            }

            try
            {
                return FacadeResult<Core.Scenario>.Created(
                    _repository.Create(
                        scenario,
                        _environment.ObstacleSlotIds,
                        _auth,
                        _simulation));
            }
            catch (Exception ex)
            {
                return Fail<Core.Scenario>(ErrorMapper.Map(ex));
            }
        }

        public FacadeResult<Core.Scenario> ConfigureScenario(
            string scenarioId,
            string[] enabledObstacles,
            string informationCue,
            int? timeLimitSec)
        {
            FacadeResult blocked =
                Require(Permission.EditScenario)
                ?? EnsureNotRunning();

            if (blocked != null)
                return Fail<Core.Scenario>(blocked);

            string error =
                RequestValidator.ValidateScenarioId(scenarioId);

            if (error != null)
            {
                return FacadeResult<Core.Scenario>.Failed(
                    FacadeStatus.Malformed,
                    FacadeErrorCode.MalformedRequest,
                    error);
            }

            try
            {
                return FacadeResult<Core.Scenario>.Success(
                    _repository.Configure(
                        scenarioId,
                        enabledObstacles,
                        informationCue,
                        timeLimitSec,
                        _environment.ObstacleSlotIds,
                        _auth,
                        _simulation));
            }
            catch (Exception ex)
            {
                return Fail<Core.Scenario>(ErrorMapper.Map(ex));
            }
        }

        public FacadeResult<Core.Scenario> SelectScenario(
            string scenarioId)
        {
            FacadeResult blocked =
                Require(Permission.LoadScenario)
                ?? EnsureNotRunning();

            if (blocked != null)
                return Fail<Core.Scenario>(blocked);

            string error =
                RequestValidator.ValidateScenarioId(scenarioId);

            if (error != null)
            {
                return FacadeResult<Core.Scenario>.Failed(
                    FacadeStatus.Malformed,
                    FacadeErrorCode.MalformedRequest,
                    error);
            }

            try
            {
                return FacadeResult<Core.Scenario>.Success(
                    _activeStore.Select(
                        scenarioId,
                        _environment.ObstacleSlotIds,
                        _auth));
            }
            catch (System.IO.FileNotFoundException)
            {
                return FacadeResult<Core.Scenario>.Failed(
                    FacadeStatus.NotFound,
                    FacadeErrorCode.NotFound,
                    "Scenario not found.");
            }
            catch (Exception ex)
            {
                return Fail<Core.Scenario>(ErrorMapper.Map(ex));
            }
        }

        /// <summary>Allowed for every role (FR-12).</summary>
        public FacadeResult<Core.Scenario> GetActiveScenario()
        {
            try
            {
                Core.Scenario active =
                    _activeStore.GetActiveScenario(
                        _environment.ObstacleSlotIds);

                if (active == null)
                {
                    return FacadeResult<Core.Scenario>.Failed(
                        FacadeStatus.NotFound,
                        FacadeErrorCode.NoActiveScenario,
                        "No scenario is selected.");
                }

                return FacadeResult<Core.Scenario>.Success(active);
            }
            catch (Exception ex)
            {
                return Fail<Core.Scenario>(ErrorMapper.Map(ex));
            }
        }

        // ------------------------------------------------------------
        // Sessions (IF-3, FR-12 to FR-17, FR-28 to FR-32)
        // ------------------------------------------------------------

        /// <summary>
        /// Starts the scenario the researcher selected. The participant
        /// never picks a scenario (FR-11, FR-12). While the simulation
        /// runs, M2 treats the configuration as locked (ConfigLock).
        /// </summary>
        public FacadeResult<SessionInfo> StartSession()
        {
            FacadeResult denied = Require(Permission.RunSession);

            if (denied != null)
                return Fail<SessionInfo>(denied);

            if (_simulation.IsRunning)
            {
                return FacadeResult<SessionInfo>.Failed(
                    FacadeStatus.Conflict,
                    FacadeErrorCode.SessionInProgress,
                    "Session is in progress.");
            }

            IEventLogger logger = null;
            bool subscribed = false;

            try
            {
                Core.Scenario scenario =
                    _activeStore.GetActiveScenario(
                        _environment.ObstacleSlotIds);

                if (scenario == null)
                {
                    return FacadeResult<SessionInfo>.Failed(
                        FacadeStatus.Conflict,
                        FacadeErrorCode.NoActiveScenario,
                        "No scenario is selected.");
                }

                _last = null;
                _environment.ApplyScenario(scenario);

                logger = _loggerFactory();

                string sessionId = logger.BeginSession(
                    scenario.scenarioId, _user);

                _logger = logger;

                _simulation.OnEvent += logger.Log;
                _simulation.OnEvent += OnSimulationEvent;
                subscribed = true;

                _simulation.Run(
                    ScenarioMapper.ToScenarioData(scenario));
                _startedUtc = DateTime.UtcNow;

                return FacadeResult<SessionInfo>.Created(
                    new SessionInfo(
                        sessionId,
                        scenario.scenarioId,
                        scenario.revision,
                        scenario.timeLimitSec));
            }
            catch (Exception ex)
            {
                if (subscribed)
                {
                    _simulation.OnEvent -= logger.Log;
                    _simulation.OnEvent -= OnSimulationEvent;
                }

                if (logger != null)
                    logger.Dispose();

                _logger = null;

                return Fail<SessionInfo>(ErrorMapper.Map(ex));
            }
        }

        public FacadeResult StopSession()
        {
            FacadeResult denied = Require(Permission.RunSession);

            if (denied != null)
                return denied;

            if (!_simulation.IsRunning)
            {
                return FacadeResult.Fail(
                    FacadeStatus.Conflict,
                    FacadeErrorCode.StateConflict,
                    "No session is in progress.");
            }

            try
            {
                _simulation.Stop();

                return FacadeResult.NoContent();
            }
            catch (Exception ex)
            {
                return ErrorMapper.Map(ex);
            }
        }

        /// <summary>
        /// Read-only summary of the session that just ended (FR-31,
        /// FR-32). Returns 409 while a session is still running.
        /// </summary>
        public void ClearSummary() { _last=null; }
        public FacadeResult<SessionSummary> GetLastSummary()
        {
            FacadeResult denied = Require(Permission.ViewSummary);

            if (denied != null)
                return Fail<SessionSummary>(denied);

            if (_simulation.IsRunning || _last == null)
            {
                return FacadeResult<SessionSummary>.Failed(
                    FacadeStatus.Conflict,
                    FacadeErrorCode.StateConflict,
                    "No finished session.");
            }

            return FacadeResult<SessionSummary>.Success(_last);
        }

        private void OnSimulationEvent(LogEvent e)
        {
            if (e.Type != EvacAI.Core.EventType.SessionEnd)
                return;

            IEventLogger logger = _logger;

            _simulation.OnEvent -= OnSimulationEvent;

            if (logger != null)
                _simulation.OnEvent -= logger.Log;

            _last = _simulation.BuildSummary();

            try
            {
                if (logger != null)
                    logger.EndSession(_last);
            }
            catch (Exception ex)
            {
                // NFR-11: a failed write must not crash the app, and
                // the summary is still shown from memory.
                UnityEngine.Debug.LogError(
                    "Session record could not be saved: " +
                    ex.Message);
            }

            _logger = null;
        }

        // ------------------------------------------------------------
        // Guards
        // ------------------------------------------------------------

        private FacadeResult Require(Permission permission)
        {
            if (_auth.HasPermission(permission))
                return null;

            return FacadeResult.Fail(
                FacadeStatus.Forbidden,
                FacadeErrorCode.RoleNotPermitted,
                "Permission denied.");
        }

        private FacadeResult EnsureNotRunning()
        {
            if (!_simulation.IsRunning)
                return null;

            return FacadeResult.Fail(
                FacadeStatus.Conflict,
                FacadeErrorCode.SessionInProgress,
                "Session is in progress.");
        }

        private static FacadeResult<T> Fail<T>(FacadeResult failure)
        {
            return FacadeResult<T>.Failed(failure);
        }
    }

    /// <summary>
    /// Converts the M2 scenario (what the researcher configures) into
    /// the ScenarioData the current M1 simulation runs.
    /// TODO(EV-15, M1): once M1 defines what Run needs (obstacles, cue,
    /// alarm, exits), map those fields here.
    /// </summary>
    internal static class ScenarioMapper
    {
        public static ScenarioData ToScenarioData(
            Core.Scenario scenario)
        {
            return new ScenarioData
            {
                Id = scenario.scenarioId,
                Name = scenario.scenarioId,
                TimeLimitSeconds = scenario.timeLimitSec
            };
        }
    }
}
