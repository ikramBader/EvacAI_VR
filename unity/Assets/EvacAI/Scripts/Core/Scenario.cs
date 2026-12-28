using System;

namespace EvacAI.Core
{
    [Serializable]
    public class Scenario
    {
        public string schemaVersion = "1.0";

        public string scenarioId;

        public int revision = 1;

        public string[] enabledObstacles =
            new string[0];

        public string informationCue = "";

        public int timeLimitSec;
    }
}