using UnityEngine;

namespace EvacAI.M1Simulation
{
    /// <summary>FR-02: uniquely identified exit. FR-08: owns a static (non-dynamic) exit sign.</summary>
    [DisallowMultipleComponent]
    public sealed class BuildingExit : MonoBehaviour
    {
        [SerializeField] private string exitId = "";
        [SerializeField] private string label = "";
        [SerializeField] private GameObject exitSign;
        [SerializeField] private Collider exitTrigger; // used by FR-07 exit detection

        public string ExitId => exitId;
        public string Label => label;
        public Vector3 Position => transform.position;
        public GameObject ExitSign => exitSign;
        public Collider ExitTrigger => exitTrigger;
        public bool HasStaticSign => exitSign != null;
        public bool IsSignDynamic => false; // FR-08: signs are static by design

        public void Configure(string id, string exitLabel, GameObject sign, Collider trigger)
        {
            exitId = id; label = exitLabel; exitSign = sign; exitTrigger = trigger;
        }

        public void SetIdentity(string id, string exitLabel)
        {
            exitId = id; label = exitLabel;
        }

        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(exitId)) { error = $"'{name}': exitId is empty (FR-02)."; return false; }
            if (string.IsNullOrWhiteSpace(label)) { error = $"'{exitId}': label is empty (FR-02)."; return false; }
            if (!HasStaticSign) { error = $"'{exitId}': missing static exit sign (FR-08)."; return false; }
            error = null;
            return true;
        }
    }
}
