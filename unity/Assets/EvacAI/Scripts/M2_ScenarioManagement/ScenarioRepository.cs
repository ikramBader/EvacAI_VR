using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using EvacAI.Core;

namespace EvacAI.Scenario
{
    public class ScenarioRepository : IScenarioRepository
    {
        private readonly string _directory;

        public ScenarioRepository()
            : this(Path.Combine(
                Application.persistentDataPath,
                "EvacAI",
                "scenarios"))
        {
        }

        public ScenarioRepository(string directory)
        {
            _directory = directory;
        }

        public Core.Scenario Create(
            Core.Scenario scenario,
            IEnumerable<string> validObstacleSlots,
            IAuthService auth,
            ISimulation simulation)
        {
            if (auth == null ||
                !auth.IsResearcherAuthenticated ||
                !auth.HasPermission(
                    Permission.EditScenario))
            {
                throw new UnauthorizedAccessException(
                    "Researcher access required.");
            }

            if (simulation == null)
            {
                throw new InvalidOperationException(
                    "Session state is unavailable.");
            }

            new ConfigLock(simulation).EnsureUnlocked();

            if (scenario == null)
            {
                throw new InvalidDataException(
                    "Scenario is required.");
            }

            var created = new Core.Scenario
            {
                schemaVersion = "1.0",

                scenarioId = scenario.scenarioId,

                revision = 1,

                enabledObstacles =
                    scenario.enabledObstacles == null
                    ? null
                    : (string[])
                        scenario.enabledObstacles.Clone(),

                informationCue =
                    scenario.informationCue,

                timeLimitSec =
                    scenario.timeLimitSec
            };

            string error =
                ScenarioValidator.ValidateScenario(
                    created,
                    validObstacleSlots);

            if (error != null)
                throw new InvalidDataException(error);

            Directory.CreateDirectory(_directory);

            string filePath = Path.Combine(
                _directory,
                created.scenarioId + ".json");

            if (File.Exists(filePath))
            {
                throw new InvalidOperationException(
                    "Scenario already exists.");
            }

            string tempPath =
                filePath + "." +
                Guid.NewGuid().ToString("N") +
                ".tmp";

            try
            {
                string json =
                    JsonUtility.ToJson(created, true);

                byte[] bytes =
                    new UTF8Encoding(false)
                        .GetBytes(json);

                using (var stream = new FileStream(
                    tempPath,
                    FileMode.CreateNew,
                    FileAccess.Write))
                {
                    stream.Write(
                        bytes,
                        0,
                        bytes.Length);

                    stream.Flush(true);
                }

                File.Move(tempPath, filePath);

                return created;
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }
        public Core.Scenario Configure(
    string scenarioId,
    string[] enabledObstacles,
    string informationCue,
    int? timeLimitSec,
    IEnumerable<string> validObstacleSlots,
    IAuthService auth,
    ISimulation simulation)
        {
            if (auth == null ||
                !auth.IsResearcherAuthenticated ||
                !auth.HasPermission(
                    Permission.EditScenario))
            {
                throw new UnauthorizedAccessException(
                    "Researcher access required.");
            }

            new ConfigLock(simulation).EnsureUnlocked();

            if (string.IsNullOrEmpty(scenarioId) ||
                !System.Text.RegularExpressions.Regex.IsMatch(
                    scenarioId,
                    @"\A[A-Za-z0-9_-]{1,64}\z"))
            {
                throw new InvalidDataException(
                    "Invalid scenarioId.");
            }

            string filePath = Path.Combine(
                _directory,
                scenarioId + ".json");

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException(
                    "Scenario not found.");
            }

            var scenario =
                JsonUtility.FromJson<Core.Scenario>(
                    File.ReadAllText(filePath));

            string existingError =
                ScenarioValidator.ValidateScenario(
                    scenario,
                    validObstacleSlots);

            if (existingError != null)
                throw new InvalidDataException(existingError);

            if (scenario.scenarioId != scenarioId)
            {
                throw new InvalidDataException(
                    "Scenario ID does not match file name.");
            }

            if (enabledObstacles != null)
            {
                scenario.enabledObstacles =
                    (string[])enabledObstacles.Clone();
            }

            if (informationCue != null)
            {
                scenario.informationCue =
                    informationCue;
            }

            if (timeLimitSec.HasValue)
            {
                scenario.timeLimitSec =
                    timeLimitSec.Value;
            }

            string error =
                ScenarioValidator.ValidateScenario(
                    scenario,
                    validObstacleSlots);

            if (error != null)
                throw new InvalidDataException(error);

            scenario.revision =
                checked(scenario.revision + 1);

            string tempPath =
                filePath + "." +
                Guid.NewGuid().ToString("N") +
                ".tmp";

            try
            {
                string json =
                    JsonUtility.ToJson(scenario, true);

                byte[] bytes =
                    new UTF8Encoding(false)
                        .GetBytes(json);

                using (var stream = new FileStream(
                    tempPath,
                    FileMode.CreateNew,
                    FileAccess.Write))
                {
                    stream.Write(
                        bytes,
                        0,
                        bytes.Length);

                    stream.Flush(true);
                }

                File.Replace(
                    tempPath,
                    filePath,
                    null);

                return scenario;
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }
        public Core.Scenario LoadScenario(
            string scenarioId,
            IEnumerable<string> validObstacleSlots)
        {
            if (string.IsNullOrEmpty(scenarioId) ||
                !System.Text.RegularExpressions.Regex.IsMatch(
                    scenarioId,
                    @"\A[A-Za-z0-9_-]{1,64}\z"))
            {
                throw new InvalidDataException(
                    "Invalid scenarioId.");
            }

            string filePath = Path.Combine(
                _directory,
                scenarioId + ".json");

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException(
                    "Scenario not found.");
            }

            var scenario =
                JsonUtility.FromJson<Core.Scenario>(
                    File.ReadAllText(filePath));

            string error =
                ScenarioValidator.ValidateScenario(
                    scenario,
                    validObstacleSlots);

            if (error != null)
            {
                throw new InvalidDataException(error);
            }

            if (scenario.scenarioId != scenarioId)
            {
                throw new InvalidDataException(
                    "Scenario ID does not match file name.");
            }

            return scenario;
        }

        public IReadOnlyList<string> ListScenarioIds()
        {
            var ids = new List<string>();

            if (!Directory.Exists(_directory))
            {
                return ids;
            }

            foreach (string file in
                Directory.GetFiles(_directory, "*.json"))
            {
                ids.Add(
                    Path.GetFileNameWithoutExtension(file));
            }

            ids.Sort(StringComparer.Ordinal);

            return ids;
        }
    }
}