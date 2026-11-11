using TMPro;
using UnityEngine;
using EvacAI.Facade;

namespace EvacAI.SummaryUI
{
    /// <summary>M5: shows end-of-session summary. Talks to the facade only.</summary>
    public class SummaryPresenter : MonoBehaviour
    {
        [SerializeField] private EvacAIFacade facade;
        [SerializeField] private TMP_Text label;

        public void Refresh()
        {
            var s = facade.GetLastSummary();
            label.text = s == null
                ? "No summary available."
                : $"Scenario: {s.ScenarioId}\nTime: {s.DurationSeconds:F1}s\nEvacuated: {s.AgentsEvacuated}/{s.AgentsTotal} ({s.EvacuationRate:P0})";
        }
    }
}
