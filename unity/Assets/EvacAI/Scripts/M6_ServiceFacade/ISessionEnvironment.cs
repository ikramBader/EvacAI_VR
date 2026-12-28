using System.Collections.Generic;

namespace EvacAI.Facade
{
    /// <summary>
    /// What the facade needs from the scene (M1). Keeping it behind an
    /// interface lets the facade logic be unit-tested without Unity
    /// objects.
    /// </summary>
    public interface ISessionEnvironment
    {
        /// <summary>IDs of the fixed obstacle slots in the building.</summary>
        IReadOnlyCollection<string> ObstacleSlotIds { get; }

        /// <summary>
        /// Called once when a session starts: enable exactly the
        /// scenario's obstacles (FR-13).
        /// </summary>
        void ApplyScenario(Core.Scenario scenario);
    }
}
