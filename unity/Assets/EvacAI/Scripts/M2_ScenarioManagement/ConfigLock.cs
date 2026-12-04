using System;
using EvacAI.Core;

namespace EvacAI.Scenario
{
    public sealed class ConfigLock
    {
        private readonly ISimulation _simulation;

        public ConfigLock(ISimulation simulation)
        {
            _simulation = simulation
                ?? throw new ArgumentNullException(
                    nameof(simulation));
        }

        public bool IsLocked =>
            _simulation.IsRunning;

        public void EnsureUnlocked()
        {
            if (IsLocked)
            {
                throw new InvalidOperationException(
                    "Session is in progress.");
            }
        }
    }
}