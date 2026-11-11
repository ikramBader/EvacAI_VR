using EvacAI.Core;

namespace EvacAI.Scenario
{
    public static class ScenarioValidator
    {
        /// <returns>null if valid, otherwise an error message.</returns>
        public static string Validate(ScenarioData s)
        {
            if (s == null) return "empty scenario";
            if (string.IsNullOrEmpty(s.Id)) return "missing Id";
            if (s.AgentCount <= 0) return "AgentCount must be > 0";
            if (s.Exits == null || s.Exits.Count == 0) return "at least one exit required";
            if (s.TimeLimitSeconds <= 0) return "TimeLimitSeconds must be > 0";
            return null;
        }
    }
}
