using EventType = EvacAI.Core.EventType;
using System;
using UnityEngine;
using EvacAI.Core;

namespace EvacAI.Simulation
{
    /// <summary>M1: drives the evacuation simulation loop. Emits LogEvents; never writes files itself.</summary>
    public class SimulationController : MonoBehaviour, ISimulation
    {
        [SerializeField] private AgentSpawner spawner;
        [SerializeField] private HazardController hazards;

        public event Action<LogEvent> OnEvent;
        public bool IsRunning { get; private set; }

        private ScenarioData _scenario;
        private float _startTime;
        private int _evacuated;
        public float Elapsed => Mathf.Min(Time.time-_startTime,_scenario.TimeLimitSeconds);
        public bool ReachExit(string id)
        {
            if (!IsRunning || string.IsNullOrEmpty(id)) return false;
            if (Elapsed >= _scenario.TimeLimitSeconds) { Stop(); return false; }
            IsRunning=false;
            Emit(EventType.ExitReached,"participant",id);
            Emit(EventType.SessionEnd,"system","Completed");
            return true;
        }

        public void Run(ScenarioData scenario)
        {
            _scenario = scenario;
            _startTime = Time.time;
            _evacuated = 0;
            IsRunning = true;
            if (spawner != null) spawner.Spawn(scenario.AgentCount, OnAgentExited);
            if (hazards != null) hazards.Schedule(scenario.Hazards, Emit);
            Emit(EventType.SessionStart, "system", scenario.Id);
        }

        public void Stop()
        {
            if (!IsRunning) return;
            IsRunning = false;
            Emit(EventType.SessionEnd, "system", $"evacuated={_evacuated}");
        }

        public SessionSummary BuildSummary() => new SessionSummary
        {
            ScenarioId = _scenario?.Id,
            DurationSeconds = Time.time - _startTime,
            AgentsTotal = _scenario?.AgentCount ?? 0,
            AgentsEvacuated = _evacuated
        };

        private void Update()
        {
            if (IsRunning && Time.time - _startTime >= _scenario.TimeLimitSeconds) Stop();
        }

        private void OnAgentExited(string agentId, string exitId)
        {
            _evacuated++;
            Emit(EventType.ExitReached, agentId, exitId);
            // Only the participant or timer can finish the trial.
        }

        private void Emit(EventType type, string actor, string payload) => Emit(new LogEvent(Elapsed, type, actor, payload));
        private void Emit(LogEvent e) => OnEvent?.Invoke(e);
    }
}
