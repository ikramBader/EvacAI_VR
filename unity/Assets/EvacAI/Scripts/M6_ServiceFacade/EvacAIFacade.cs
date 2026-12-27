using System;
using System.Collections.Generic;
using UnityEngine;
using EvacAI.Auth;
using EvacAI.Core;
using EvacAI.DataLogging;
using EvacAI.Scenario;
using EvacAI.Simulation;
using EventType = EvacAI.Core.EventType;

namespace EvacAI.Facade
{
    /// <summary>
    /// M6: single entry point for the UI (M5). A thin Unity wrapper:
    /// all the logic lives in FacadeService. The old IEvacAIFacade
    /// members are kept so existing UI code (LoginView, ...) still
    /// works; the new members return a FacadeResult with a status code.
    /// </summary>
    public partial class EvacAIFacade : MonoBehaviour, IEvacAIFacade
    {
        [SerializeField]
        private SimulationController simulation;

        [Tooltip(
            "Optional. If empty, obstacle slots are found in the " +
            "loaded scene(s).")]
        [SerializeField]
        private ObstacleSlot[] obstacleSlots;

        private FacadeService _service;
        [SerializeField] private Transform participant;
        private CsvEventLogger sessionLogger;

        private IEventLogger CreateSessionLogger()
        {
            var target = participant;
            if (target == null && Camera.main != null) target = Camera.main.transform;
            if (target == null) Debug.LogWarning("EV-19: no participant or main camera.");
            sessionLogger = new CsvEventLogger(target, ShortestExitPath);
            return sessionLogger;
        }

        private void LateUpdate()
        {
            sessionLogger?.SampleFrame();
        }

        private static float ShortestExitPath(Vector3 origin)
        {
            var building = UnityEngine.Object.FindObjectOfType<EvacAI.M1Simulation.BuildingController>();
            UnityEngine.AI.NavMeshHit from;
            if (building == null || !UnityEngine.AI.NavMesh.SamplePosition(
                origin, out from, 2.5f, UnityEngine.AI.NavMesh.AllAreas)) return -1f;

            float best = float.PositiveInfinity;
            var path = new UnityEngine.AI.NavMeshPath();
            foreach (var exit in building.Exits)
            {
                if (exit == null || !exit.isActiveAndEnabled) continue;
                UnityEngine.AI.NavMeshHit to;
                if (!UnityEngine.AI.NavMesh.SamplePosition(exit.Position, out to, 1.5f,
                    UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (!UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position,
                    UnityEngine.AI.NavMesh.AllAreas, path) ||
                    path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                var corners = path.corners;
                float length = 0;
                for (int i = 1; i < corners.Length; i++)
                {
                    var delta = corners[i] - corners[i - 1];
                    delta.y = 0;
                    length += delta.magnitude;
                }
                if (corners.Length > 0) best = Mathf.Min(best, length);
            }
            return float.IsInfinity(best) ? -1f : best;
        }

        private FacadeService Service
        {
            get
            {
                if (_service == null)
                    _service = BuildService();

                return _service;
            }
        }

        private void Awake()
        {
            // Build early so configuration errors show at startup.
            if (_service == null)
                _service = BuildService();
        }

        private FacadeService BuildService()
        {
            // The login scene may have no simulation assigned. Use a
            // stand-in so login and scenario management still work.
            ISimulation sim = simulation != null
                ? (ISimulation)simulation
                : new UnavailableSimulation();

            return new FacadeService(
                new LocalAuthService(),
                new ScenarioRepository(),
                sim,
                new SceneSessionEnvironment(obstacleSlots),
                CreateSessionLogger);
        }

        // ------------------------------------------------------------
        // IEvacAIFacade (kept for existing UI code)
        // ------------------------------------------------------------

        public UserRole CurrentRole
        {
            get { return Service.CurrentRole; }
        }

        public bool IsResearcherAuthenticated
        {
            get { return Service.IsResearcherAuthenticated; }
        }

        public int LockoutRemainingSeconds
        {
            get { return Service.LockoutRemainingSeconds; }
        }

        public bool LoginWithPin(string pin)
        {
            return Service.Login(pin).IsSuccess;
        }

        public void Logout()
        {
            Service.Logout();
        }

        public IReadOnlyList<string> GetScenarios()
        {
            FacadeResult<IReadOnlyList<string>> result =
                Service.ListScenarios();

            return result.IsSuccess
                ? result.Value
                : new List<string>();
        }

        /// <summary>
        /// Legacy signature. The participant does not choose the
        /// scenario: the researcher's active scenario is started
        /// (FR-11, FR-12). A non-empty scenarioId must match it.
        /// </summary>
        public bool StartSession(string scenarioId)
        {
            if (!string.IsNullOrEmpty(scenarioId) &&
                scenarioId != Service.ActiveScenarioId)
            {
                return false;
            }

            return Service.StartSession().IsSuccess;
        }

        public void StopSession()
        {
            Service.StopSession();
        }

        public SessionSummary GetLastSummary()
        {
            FacadeResult<SessionSummary> result =
                Service.GetLastSummary();

            return result.IsSuccess ? result.Value : null;
        }

        // ------------------------------------------------------------
        // New API: returns a status code and error code
        // ------------------------------------------------------------

        public FacadeResult<UserRole> Login(string pin)
        {
            return Service.Login(pin);
        }

        public FacadeResult<IReadOnlyList<string>> ListScenarios()
        {
            return Service.ListScenarios();
        }

        public FacadeResult<Core.Scenario> CreateScenario(
            Core.Scenario scenario)
        {
            return Service.CreateScenario(scenario);
        }

        public FacadeResult<Core.Scenario> ConfigureScenario(
            string scenarioId,
            string[] enabledObstacles,
            string informationCue,
            int? timeLimitSec)
        {
            return Service.ConfigureScenario(
                scenarioId,
                enabledObstacles,
                informationCue,
                timeLimitSec);
        }

        public FacadeResult<Core.Scenario> SelectScenario(
            string scenarioId)
        {
            return Service.SelectScenario(scenarioId);
        }

        public FacadeResult<Core.Scenario> GetActiveScenario()
        {
            return Service.GetActiveScenario();
        }

        public FacadeResult<SessionInfo> StartSession()
        {
            return Service.StartSession();
        }

        public FacadeResult StopSessionResult()
        {
            return Service.StopSession();
        }

        public FacadeResult<SessionSummary> GetSummary()
        {
            return Service.GetLastSummary();
        }

        // ------------------------------------------------------------
        // Scene helpers
        // ------------------------------------------------------------

        private sealed class SceneSessionEnvironment
            : ISessionEnvironment, IBuildingInfo
        {
            private readonly ObstacleSlot[] _configured;

            public SceneSessionEnvironment(ObstacleSlot[] configured)
            {
                _configured = configured;
            }

            public IReadOnlyCollection<string> ObstacleSlotIds
            {
                get
                {
                    var ids = new List<string>();

                    foreach (ObstacleSlot slot in Slots())
                    {
                        if (slot != null &&
                            !string.IsNullOrEmpty(slot.SlotId))
                        {
                            ids.Add(slot.SlotId);
                        }
                    }

                    return ids;
                }
            }

            public IReadOnlyCollection<string> ExitIds
            {
                get
                {
                    var ids = new List<string>();
#pragma warning disable CS0618
                    var b = UnityEngine.Object
                        .FindObjectOfType<EvacAI.M1Simulation.BuildingController>(true);
#pragma warning restore CS0618
                    if (b != null)
                    {
                        foreach (var e in b.Exits)
                        {
                            if (e != null)
                                ids.Add(e.ExitId);
                        }
                    }

                    return ids;
                }
            }


            public void ApplyScenario(Core.Scenario scenario)
            {
                foreach (ObstacleSlot slot in Slots())
                {
                    if (slot == null)
                        continue;

                    slot.SetEnabled(
                        Array.IndexOf(
                            scenario.enabledObstacles,
                            slot.SlotId) >= 0);
                }

                // TODO(EV-15, M1): show scenario.informationCue as a
                // text sign (FR-15) and play the alarm (FR-14).
            }

            private ObstacleSlot[] Slots()
            {
                if (_configured != null && _configured.Length > 0)
                    return _configured;

#pragma warning disable CS0618
                return UnityEngine.Object
                    .FindObjectsOfType<ObstacleSlot>(true);
#pragma warning restore CS0618
            }
        }

        /// <summary>
        /// Used when no SimulationController is assigned (for example
        /// in the login scene). Nothing ever runs, so config is never
        /// locked, and starting a session fails with a clear message.
        /// </summary>
        private sealed class UnavailableSimulation : ISimulation
        {
            public event Action<LogEvent> OnEvent
            {
                add { }
                remove { }
            }

            public bool IsRunning
            {
                get { return false; }
            }

            public void Run(ScenarioData scenario)
            {
                throw new InvalidOperationException(
                    "Simulation is not available in this scene.");
            }

            public void Stop()
            {
            }

            public SessionSummary BuildSummary()
            {
                return null;
            }
        }
    }
}
