using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using EvacAI.Core;

namespace EvacAI.Scenario
{
    public class ScenarioRepository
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

            if (simulation.IsRunning)
            {
                throw new InvalidOperationException(
                    "Session is in progress.");
            }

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
    }
}