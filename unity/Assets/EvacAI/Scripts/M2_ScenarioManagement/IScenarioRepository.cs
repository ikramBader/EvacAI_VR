using System.Collections.Generic;
using EvacAI.Core;

namespace EvacAI.Scenario
{
    public interface IScenarioReader
    {
        IReadOnlyList<string> ListScenarioIds();
        Core.Scenario LoadScenario(string scenarioId, IEnumerable<string> validObstacleSlots);
    }

    public interface IScenarioRepository : IScenarioReader
    {
        Core.Scenario Create(Core.Scenario scenario, IEnumerable<string> validObstacleSlots,
            IAuthService auth, ISimulation simulation);
        Core.Scenario Configure(string scenarioId, string[] enabledObstacles,
            string informationCue, int? timeLimitSec, IEnumerable<string> validObstacleSlots,
            IAuthService auth, ISimulation simulation);
    }
}
