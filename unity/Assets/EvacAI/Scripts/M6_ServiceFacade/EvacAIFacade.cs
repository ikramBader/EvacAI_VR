using System.Collections.Generic;
using UnityEngine;
using EvacAI.Core;
using EvacAI.Auth;
using EvacAI.DataLogging;
using EvacAI.Scenario;
using EvacAI.Simulation;
using EventType = EvacAI.Core.EventType;

namespace EvacAI.Facade
{
    /// <summary>M6: single entry point. Wires M1-M4 together; M5 (UI) talks only to IEvacAIFacade.</summary>
    public class EvacAIFacade : MonoBehaviour, IEvacAIFacade
    {
        [SerializeField] private SimulationController simulation;

        private IAuthService _auth;
        private IScenarioProvider _scenarios;
        private IEventLogger _logger;
        private string _user;
        private SessionSummary _last;

        public UserRole CurrentRole { get; private set; }

        private void Awake()
        {
            var auth = new LocalAuthService();
            auth.AddUser("admin", "change-me", UserRole.Admin);       // TODO: load from secure local store
            auth.AddUser("researcher", "change-me", UserRole.Researcher);
            _auth = auth;
            _scenarios = new JsonScenarioProvider();
        }

        public bool Login(string username, string password)
        {
            if (!_auth.TryLogin(username, password, out var role)) return false;
            _user = username; CurrentRole = role; return true;
        }

        public IReadOnlyList<string> GetScenarios()
            => _auth.IsAllowed(CurrentRole, Permission.LoadScenario) ? _scenarios.ListScenarioIds() : new List<string>();

        public bool StartSession(string scenarioId)
        {
            if (!_auth.IsAllowed(CurrentRole, Permission.RunSession) || simulation.IsRunning) return false;
            var scenario = _scenarios.Load(scenarioId);
            _logger = new CsvEventLogger();
            _logger.BeginSession(scenarioId, _user);
            simulation.OnEvent += _logger.Log;
            simulation.OnEvent += OnSimEvent;
            simulation.Run(scenario);
            return true;
        }

        public void StopSession() => simulation.Stop();

        public SessionSummary GetLastSummary()
            => _auth.IsAllowed(CurrentRole, Permission.ViewSummary) ? _last : null;

        private void OnSimEvent(LogEvent e)
        {
            if (e.Type != EventType.SessionEnd) return;
            simulation.OnEvent -= _logger.Log;
            simulation.OnEvent -= OnSimEvent;
            _last = simulation.BuildSummary();
            _logger.EndSession(_last);
        }
    }
}
