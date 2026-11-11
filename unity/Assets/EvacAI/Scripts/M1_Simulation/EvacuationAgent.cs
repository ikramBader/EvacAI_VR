using System;
using UnityEngine;
using UnityEngine.AI;

namespace EvacAI.Simulation
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class EvacuationAgent : MonoBehaviour
    {
        private NavMeshAgent _nav;
        private Transform _target;
        private string _id;
        private Action<string, string> _onExit;

        public void Init(string id, Transform[] exits, Action<string, string> onExit)
        {
            _id = id; _onExit = onExit;
            _nav = GetComponent<NavMeshAgent>();
            _target = Nearest(exits);
            _nav.SetDestination(_target.position);
        }

        private Transform Nearest(Transform[] exits)
        {
            Transform best = exits[0]; float bd = float.MaxValue;
            foreach (var e in exits) { var d = (e.position - transform.position).sqrMagnitude; if (d < bd) { bd = d; best = e; } }
            return best;
        }

        private void Update()
        {
            if (_target != null && !_nav.pathPending && _nav.remainingDistance <= _nav.stoppingDistance + 0.2f)
            {
                _onExit?.Invoke(_id, _target.name);
                Destroy(gameObject);
            }
        }
    }
}
