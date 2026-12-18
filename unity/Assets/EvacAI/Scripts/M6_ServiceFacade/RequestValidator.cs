using System.Text.RegularExpressions;

namespace EvacAI.Facade
{
    /// <summary>
    /// M6 RequestValidator: cheap shape checks done before a request
    /// reaches a domain module. Each method returns null when the input
    /// is valid, otherwise an error message (same style as
    /// ScenarioValidator).
    /// </summary>
    public static class RequestValidator
    {
        public const int MaxPinLength = 12;

        private static readonly Regex ScenarioIdPattern =
            new Regex(@"\A[A-Za-z0-9_-]{1,64}\z");

        /// <summary>
        /// Only the shape is checked here. A well-formed but wrong PIN
        /// must still reach M4 so it counts toward the lockout.
        /// </summary>
        public static string ValidatePin(string pin)
        {
            if (string.IsNullOrEmpty(pin))
                return "PIN is required.";

            if (pin.Length > MaxPinLength)
                return "PIN is too long.";

            foreach (char c in pin)
            {
                if (c < '0' || c > '9')
                    return "PIN must contain digits only.";
            }

            return null;
        }

        public static string ValidateScenarioId(string scenarioId)
        {
            if (scenarioId == null ||
                !ScenarioIdPattern.IsMatch(scenarioId))
            {
                return "Invalid scenarioId.";
            }

            return null;
        }
    }
}
