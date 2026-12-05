using System.Collections.Generic;

namespace EvacAI.M1Simulation
{
    public sealed class BuildingValidationResult
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public bool IsValid => Errors.Count == 0;
    }
}
