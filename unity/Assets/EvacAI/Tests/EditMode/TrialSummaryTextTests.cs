using NUnit.Framework;
using EvacAI.Core;
using EvacAI.SummaryUI;

namespace EvacAI.Tests.EditMode
{
    public class TrialSummaryTextTests
    {
        [Test]
        public void DesktopShowsFullRouteWithoutControllerPrompt()
        {
            var route = new string('x', 100);
            var summary = new SessionSummary { Route = route, Outcome = "Aborted", Saved = false };
            var text = TrialSummaryText.Format(summary, false);
            StringAssert.Contains(route, text);
            StringAssert.Contains("N/A", text);
            StringAssert.Contains("Save failed", text);
            StringAssert.DoesNotContain("Trigger", text);
        }

        [Test]
        public void CompactSummaryPreservesRecordAndExit()
        {
            var route = new string('x', 100);
            var summary = new SessionSummary { Route = route, ExitReached = "EXIT-B", Saved = true };
            var text = TrialSummaryText.Format(summary, true);
            StringAssert.Contains("EXIT-B", text);
            StringAssert.Contains("YOUR RESULTS", text);
            StringAssert.Contains("Press B to finish", text);
            StringAssert.DoesNotContain("Trigger", text);
            StringAssert.Contains("Path efficiency", text);
            StringAssert.Contains(" ... ", text);
            StringAssert.DoesNotContain("Save failed", text);
            Assert.AreEqual(route, summary.Route);
        }
    }
}
