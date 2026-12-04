using System;
using System.Collections.Generic;
using System.IO;
using EvacAI.Core;

namespace EvacAI.Scenario
{
    public sealed class ActiveScenarioStore
    {
        private readonly ScenarioRepository _repository;

        private readonly ConfigLock _configLock;

        public string ActiveScenarioId
        {
            get;
            private set;
        }

        public ActiveScenarioStore(
            ScenarioRepository repository,
            ISimulation simulation)
        {
            _repository = repository
                ?? throw new ArgumentNullException(
                    nameof(repository));

            _configLock = new ConfigLock(simulation);
        }

        private static void EnsureResearcher(
            IAuthService auth)
        {
            if (auth == null ||
                !auth.IsResearcherAuthenticated ||
                !auth.HasPermission(
                    Permission.LoadScenario))
            {
                throw new UnauthorizedAccessException(
                    "Researcher access required.");
            }
        }

        public IReadOnlyList<string> ListScenarios(
            IAuthService auth)
        {
            EnsureResearcher(auth);

            return _repository.ListScenarioIds();
        }

        public bool IsSelectable(
            string scenarioId,
            IEnumerable<string> validObstacleSlots,
            IAuthService auth)
        {
            EnsureResearcher(auth);

            if (_configLock.IsLocked)
            {
                return false;
            }

            try
            {
                _repository.LoadScenario(
                    scenarioId,
                    validObstacleSlots);

                return true;
            }
            catch (InvalidDataException)
            {
                return false;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public Core.Scenario Select(
            string scenarioId,
            IEnumerable<string> validObstacleSlots,
            IAuthService auth)
        {
            EnsureResearcher(auth);

            _configLock.EnsureUnlocked();

            var scenario =
                _repository.LoadScenario(
                    scenarioId,
                    validObstacleSlots);

            ActiveScenarioId = scenario.scenarioId;

            return scenario;
        }

        public Core.Scenario GetActiveScenario(
            IEnumerable<string> validObstacleSlots)
        {
            if (string.IsNullOrEmpty(
                ActiveScenarioId))
            {
                return null;
            }

            return _repository.LoadScenario(
                ActiveScenarioId,
                validObstacleSlots);
        }
    }
}