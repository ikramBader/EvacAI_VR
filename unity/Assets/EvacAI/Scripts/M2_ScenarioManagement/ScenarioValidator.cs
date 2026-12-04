using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EvacAI.Core;

namespace EvacAI.Scenario
{
    public static class ScenarioValidator
    {
        public static string Validate(ScenarioData s)
        {
            if (s == null)
                return "empty scenario";

            if (string.IsNullOrEmpty(s.Id))
                return "missing Id";

            if (s.AgentCount <= 0)
                return "AgentCount must be > 0";

            if (s.Exits == null || s.Exits.Count == 0)
                return "at least one exit required";

            if (s.TimeLimitSeconds <= 0)
                return "TimeLimitSeconds must be > 0";

            return null;
        }

        public static string ValidateScenario(
            Core.Scenario scenario,
            IEnumerable<string> validObstacleSlots)
        {
            if (scenario == null)
                return "Scenario is required.";

            if (scenario.schemaVersion != "1.0")
                return "Invalid schemaVersion.";

            if (string.IsNullOrEmpty(
                    scenario.scenarioId) ||
                !Regex.IsMatch(
                    scenario.scenarioId,
                    @"\A[A-Za-z0-9_-]{1,64}\z"))
            {
                return "Invalid scenarioId.";
            }

            if (scenario.revision < 1)
                return "Invalid revision.";

            if (scenario.enabledObstacles == null)
                return "enabledObstacles is required.";

            if (scenario.informationCue == null ||
                scenario.informationCue.Length > 120)
            {
                return "Invalid informationCue.";
            }

            if (scenario.timeLimitSec < 1)
                return "Invalid timeLimitSec.";

            if (validObstacleSlots == null)
                return "Obstacle slots are unavailable.";

            var validSlots = new HashSet<string>(
                validObstacleSlots,
                StringComparer.Ordinal);

            var selectedSlots = new HashSet<string>(
                StringComparer.Ordinal);

            foreach (string slot in
                     scenario.enabledObstacles)
            {
                if (!validSlots.Contains(slot))
                    return "Unknown obstacle slot.";

                if (!selectedSlots.Add(slot))
                    return "Duplicate obstacle slot.";
            }

            return null;
        }
    }
}