using System.Collections.Generic;
using System.IO;
using UnityEngine;
using EvacAI.Core;

namespace EvacAI.Scenario
{
    /// <summary>M2: loads scenario JSON files from StreamingAssets/Scenarios (offline).</summary>
    public class JsonScenarioProvider : IScenarioProvider
    {
        private readonly string _dir = Path.Combine(Application.streamingAssetsPath, "Scenarios");

        public IReadOnlyList<string> ListScenarioIds()
        {
            var ids = new List<string>();
            if (!Directory.Exists(_dir)) return ids;
            foreach (var f in Directory.GetFiles(_dir, "*.json")) ids.Add(Path.GetFileNameWithoutExtension(f));
            return ids;
        }

        public ScenarioData Load(string scenarioId)
        {
            var path = Path.Combine(_dir, scenarioId + ".json");
            var data = JsonUtility.FromJson<ScenarioData>(File.ReadAllText(path));
            var error = ScenarioValidator.Validate(data);
            if (error != null) throw new InvalidDataException($"Scenario '{scenarioId}': {error}");
            return data;
        }
    }
}
