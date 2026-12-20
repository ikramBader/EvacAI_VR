using EventType = EvacAI.Core.EventType;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EvacAI.Core;
using EventType = EvacAI.Core.EventType;

namespace EvacAI.Simulation
{
    public class HazardController : MonoBehaviour
    {
        public void Schedule(List<HazardData> hazards, Action<LogEvent> emit)
        {
            foreach (var h in hazards) StartCoroutine(Trigger(h, emit));
        }

        private IEnumerator Trigger(HazardData h, Action<LogEvent> emit)
        {
            yield return new WaitForSeconds(h.TriggerTime);
            // TODO: activate VFX / block exit by TargetId
            emit(new LogEvent(h.TriggerTime, EventType.HazardTriggered, h.TargetId, h.Type));
        }
    }
}
