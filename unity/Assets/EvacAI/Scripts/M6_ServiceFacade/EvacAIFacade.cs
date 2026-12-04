using EventType = EvacAI.Core.EventType;
using System.Collections.Generic;
using UnityEngine;
using EvacAI.Core;
using EvacAI.Auth;
using EvacAI.DataLogging;
using EvacAI.Scenario;
using EvacAI.Simulation;

namespace EvacAI.Facade
{
    /// <summary>
    /// M6: Single entry point for the application.
    /// </summary>
    public class EvacAIFacade : MonoBehaviour, IEvacAIFacade
    {
        [SerializeField]
        private SimulationController simulation;

        private IAuthService _auth;
        private IScenarioProvider _scenarios;
        private IEventLogger _logger;

        private string _user = "guest";
        private SessionSummary _last;

        public UserRole CurrentRole =>
            _auth.CurrentRole;

        public bool IsResearcherAuthenticated =>
            _auth.IsResearcherAuthenticated;
        public int LockoutRemainingSeconds =>
            _auth == null
                ? 0
                : _auth.LockoutRemainingSeconds;

        private void Awake()
        {
            _auth = new LocalAuthService();
            _scenarios = new JsonScenarioProvider();
        }

        public bool LoginWithPin(string pin)
        {
            bool success = _auth.TryLoginWithPin(pin);

            _user = success ? "researcher" : "guest";

            return success;
        }

        public void Logout()
        {
            _auth.Logout();
            _user = "guest";
        }

        public IReadOnlyList<string> GetScenarios()
        {
            return _auth.HasPermission(Permission.LoadScenario)
                ? _scenarios.ListScenarioIds()
                : new List<string>();
        }

        public bool StartSession(string scenarioId)
        {
            if (!_auth.HasPermission(Permission.RunSession)
                || simulation.IsRunning)
            {
                return false;
            }

            var scenario = _scenarios.Load(scenarioId);

            _logger = new CsvEventLogger();

            _logger.BeginSession(scenarioId, _user);

            simulation.OnEvent += _logger.Log;
            simulation.OnEvent += OnSimEvent;

            simulation.Run(scenario);

            return true;
        }

        public void StopSession()
        {
            if (_auth.HasPermission(Permission.RunSession))
            {
                simulation.Stop();
            }
        }

        public SessionSummary GetLastSummary()
        {
            return _auth.HasPermission(Permission.ViewSummary)
                ? _last
                : null;
        }

        private void OnSimEvent(LogEvent e)
        {
            if (e.Type != EventType.SessionEnd)
                return;

            simulation.OnEvent -= _logger.Log;
            simulation.OnEvent -= OnSimEvent;

            _last = simulation.BuildSummary();

            _logger.EndSession(_last);
        }
    }
}