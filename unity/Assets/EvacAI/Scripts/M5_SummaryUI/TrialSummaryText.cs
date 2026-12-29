using EvacAI.Core;

namespace EvacAI.SummaryUI
{
    public static class TrialSummaryText
    {
        public static string RoutePage(string route, int page, out int count)
        {
            var points = (route ?? "").Split(new[] { " > " }, System.StringSplitOptions.None);
            const int size = 3;
            count = (points.Length + size - 1) / size;
            int first = (page % count) * size;
            return $"Route {first / size + 1}/{count}   " +
                string.Join(" > ", points, first, System.Math.Min(size, points.Length - first));
        }

        public static string Format(SessionSummary summary, bool compact)
        {
            if (summary == null) return "No summary available.";
            var efficiency = summary.Efficiency < 0 ? "N/A" : summary.Efficiency.ToString("P1");
            var route = summary.Route ?? "";
            if (compact)
            {
                var points = route.Split(new[] { " > " }, System.StringSplitOptions.None);
                if (points.Length > 2)
                    route = points[0] + " ... " + points[points.Length-1];
                if (route.Length > 31)
                    route = route.Substring(0, 13) + " ... " + route.Substring(route.Length-13);
                return $"YOUR RESULTS\n{summary.Outcome}   |   {summary.ExitReached}\n" +
                    $"Time    {summary.DurationSeconds:F2} s\nDistance    {summary.Distance:F2} m\n" +
                    $"Path efficiency    {efficiency}\nRoute    {route}\n" +
                    (summary.Saved ? "" : "Save failed\n") + "Press B to finish";
            }
            return $"{summary.Outcome}   {summary.ExitReached}\n" +
                $"{summary.DurationSeconds:F2} s   {summary.Distance:F2} m   Efficiency {efficiency}\n" +
                route + (summary.Saved ? "" : "\nSave failed");
        }
    }
}
