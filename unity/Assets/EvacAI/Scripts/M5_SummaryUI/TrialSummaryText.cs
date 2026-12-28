using EvacAI.Core;

namespace EvacAI.SummaryUI
{
    public static class TrialSummaryText
    {
        public static string Format(SessionSummary summary, bool compact)
        {
            if (summary == null) return "No summary available.";
            var efficiency = summary.Efficiency < 0 ? "N/A" : summary.Efficiency.ToString("P1");
            var route = summary.Route ?? "";
            if (compact && route.Length > 64)
                route = route.Substring(0, 28) + " ... " + route.Substring(route.Length - 28);
            return $"{summary.Outcome}   {summary.ExitReached}\n" +
                $"{summary.DurationSeconds:F2} s   {summary.Distance:F2} m   Efficiency {efficiency}\n" +
                route + (summary.Saved ? "" : "\nSave failed") + (compact ? "\nTrigger to finish" : "");
        }
    }
}
