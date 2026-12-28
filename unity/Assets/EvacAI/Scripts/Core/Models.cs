using System;
using System.Collections.Generic;

namespace EvacAI.Core
{
    public enum UserRole { Participant, Operator, Researcher, Admin }
    public enum Permission { RunSession, LoadScenario, EditScenario, ViewSummary, ExportData, ManageUsers }
    public enum EventType { SessionStart, SessionEnd, AgentSpawned, AgentMoved, HazardTriggered, ExitReached, UserAction }

    [Serializable]
    public struct LogEvent
    {
        public float TimeSeconds;
        public EventType Type;
        public string Actor;
        public string Payload;

        public LogEvent(float t, EventType type, string actor, string payload = "")
        { TimeSeconds = t; Type = type; Actor = actor; Payload = payload; }
    }

    [Serializable]
    public class ScenarioData
    {
        public string Id;
        public string Name;
        public int AgentCount = 20;
        public float TimeLimitSeconds = 300f;
        public List<string> Exits = new List<string>();
        public List<HazardData> Hazards = new List<HazardData>();
    }

    [Serializable]
    public class HazardData
    {
        public string Type;          // "Fire", "Smoke", "BlockedExit"
        public float TriggerTime;    // seconds after session start
        public string TargetId;
    }

    [Serializable]
    public class SessionSummary
    {
        public string SessionId;
        public string ScenarioId;
        public float DurationSeconds;
        public string ExitReached, Outcome, Route;
        public float Efficiency = -1, Distance;
        public bool Saved;
        public int AgentsTotal;
        public int AgentsEvacuated;
        public float EvacuationRate => AgentsTotal == 0 ? 0f : (float)AgentsEvacuated / AgentsTotal;
    }
}
