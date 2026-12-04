using UnityEngine;

namespace EvacAI.Simulation
{
    public class ObstacleSlot : MonoBehaviour
    {
        [SerializeField]
        private string slotId;

        [SerializeField]
        private GameObject obstacle;

        public string SlotId => slotId;

        public void SetEnabled(bool enabled)
        {
            if (obstacle != null)
            {
                obstacle.SetActive(enabled);
            }
        }
    }
}