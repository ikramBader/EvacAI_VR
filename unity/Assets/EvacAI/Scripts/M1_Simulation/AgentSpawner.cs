using System;
using UnityEngine;

namespace EvacAI.Simulation
{
    public class AgentSpawner : MonoBehaviour
    {
        [SerializeField] private EvacuationAgent agentPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Transform[] exits;

        public void Spawn(int count, Action<string, string> onExit)
        {
            for (int i = 0; i < count; i++)
            {
                var p = spawnPoints[i % spawnPoints.Length];
                var agent = Instantiate(agentPrefab, p.position, p.rotation, transform);
                agent.Init($"agent_{i:000}", exits, onExit);
            }
        }
    }
}
