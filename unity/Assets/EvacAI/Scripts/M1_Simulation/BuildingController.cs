using System;
using System.Collections.Generic;
using UnityEngine;

namespace EvacAI.M1Simulation
{
    /// <summary>M1 Simulation: FR-01 (single floor), FR-02 (>=3 unique exits), FR-08 (static signs).</summary>
    public sealed class BuildingController : MonoBehaviour
    {
        public const int RequiredFloors = 1;
        public const int MinExits = 3;

        [SerializeField] private int floors = 1;
        [SerializeField] private List<BuildingExit> exits = new List<BuildingExit>();
        [SerializeField] private Transform startPoint;                                  // FR-04
        [SerializeField] private List<Transform> obstacleSlots = new List<Transform>(); // FR-09

        public int Floors => floors;
        public IReadOnlyList<BuildingExit> Exits => exits;
        public IReadOnlyList<Transform> ObstacleSlots => obstacleSlots;
        public Vector3 StartPosition => startPoint != null ? startPoint.position : transform.position;
        public BuildingValidationResult LastValidation { get; private set; }

        private void Awake()
        {
            var r = Validate();
            if (r.IsValid)
            {
                var ids = new List<string>();
                foreach (var e in exits) ids.Add(e.ExitId);
                Debug.Log($"[BuildingController] Validation OK: floors={floors}, exits={exits.Count} [{string.Join(", ", ids)}]");
            }
            else
            {
                foreach (var err in r.Errors) Debug.LogError($"[BuildingController] {err}", this);
            }
            foreach (var w in r.Warnings) Debug.LogWarning($"[BuildingController] {w}", this);
        }

        [ContextMenu("Validate Building")]
        private void ValidateFromMenu()
        {
            var r = Validate();
            Debug.Log(r.IsValid ? "[BuildingController] VALID" : "[BuildingController] INVALID:\n" + string.Join("\n", r.Errors));
        }

        public BuildingValidationResult Validate()
        {
            var r = new BuildingValidationResult();

            if (floors != RequiredFloors)
                r.Errors.Add($"FR-01: floors must be {RequiredFloors} (found {floors}).");

            if (exits == null || exits.Count < MinExits)
                r.Errors.Add($"FR-02: at least {MinExits} exits required (found {(exits == null ? 0 : exits.Count)}).");

            if (exits != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in exits)
                {
                    if (e == null) { r.Errors.Add("FR-02: exits list contains a missing (null) reference."); continue; }
                    if (!e.Validate(out var err)) r.Errors.Add(err);
                    if (!string.IsNullOrWhiteSpace(e.ExitId) && !seen.Add(e.ExitId))
                        r.Errors.Add($"FR-02: duplicate exitId '{e.ExitId}'.");
                }
            }

            if (startPoint == null) r.Warnings.Add("FR-04: startPoint is not assigned.");
            if (obstacleSlots == null || obstacleSlots.Count == 0) r.Warnings.Add("FR-09: no obstacle slots defined.");

            LastValidation = r;
            return r;
        }

        public bool TryGetExit(string id, out BuildingExit exit)
        {
            foreach (var e in exits)
                if (e != null && string.Equals(e.ExitId, id, StringComparison.OrdinalIgnoreCase)) { exit = e; return true; }
            exit = null;
            return false;
        }

        public void Configure(int floorCount, IEnumerable<BuildingExit> exitList, Transform start, IEnumerable<Transform> slots)
        {
            floors = floorCount;
            exits = new List<BuildingExit>(exitList);
            startPoint = start;
            obstacleSlots = new List<Transform>(slots);
        }
    }
}
