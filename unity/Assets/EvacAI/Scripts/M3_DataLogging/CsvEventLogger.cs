using EventType = EvacAI.Core.EventType;
using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using EvacAI.Core;

namespace EvacAI.DataLogging
{
    /// <summary>
    /// M3: one CSV per session in persistentDataPath/Sessions.
    /// Schema: session_id,time_s,event_type,actor,payload  (must match analytics/ loader).
    /// </summary>
    public class CsvEventLogger : IEventLogger
    {
        private StreamWriter _w;
        private string _sessionId;
        private readonly Transform participant;
        private readonly Func<Vector3, float> baseline;
        private PositionSampler sampler;
        private float start, shortest;
        private int written;

        public CsvEventLogger() { }

        public CsvEventLogger(Transform participant, Func<Vector3, float> baseline)
        {
            this.participant = participant;
            this.baseline = baseline;
        }

        public void SampleFrame()
        {
            if (sampler == null || participant == null) return;
            var p = participant.position;
            sampler.Observe(Time.time - start, p.x, p.y, p.z);
            FlushPoints();
        }

        private void FlushPoints()
        {
            while (written < sampler.Count)
            {
                var point = sampler[written++];
                Write(new LogEvent(point.t, EventType.AgentMoved, "participant",
                    JsonUtility.ToJson(point)));
            }
        }

        private void FinishRoute(float elapsed)
        {
            if (sampler == null) return;
            if (participant != null)
            {
                var p = participant.position;
                sampler.Observe(elapsed, p.x, p.y, p.z);
            }
            FlushPoints();
            var data = new SessionRecordData();
            sampler.WriteTo(data, shortest);
            sampler = null;


            var efficiency = data.pathEfficiency < 0 ? "null"
                : data.pathEfficiency.ToString("R", CultureInfo.InvariantCulture);
            Write(new LogEvent(elapsed, EventType.UserAction, "participant",
                string.Format(CultureInfo.InvariantCulture,
                    "completionTimeSec={0:R};actualPathLengthM={1:R};shortestPathLengthM={2:R};pathEfficiency={3}",
                    elapsed, data.actualPathLengthM, shortest, efficiency)));
        }

        public string BeginSession(string scenarioId, string userId)
        {
            var dir = Path.Combine(Application.persistentDataPath, "Sessions");
            Directory.CreateDirectory(dir);
            _sessionId = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{scenarioId}";
            _w = new StreamWriter(Path.Combine(dir, _sessionId + ".csv")) { AutoFlush = true };
            _w.WriteLine("session_id,time_s,event_type,actor,payload");
            Log(new LogEvent(0, EventType.UserAction, userId, "login"));
            return _sessionId;
        }

        public void Log(LogEvent e)
        {
            if (_w == null) return;
            if (e.Type == EventType.SessionStart && participant != null)
            {
                written = 0;
                start = Time.time - e.TimeSeconds;
                var p = participant.position;
                sampler = new PositionSampler(p.x, p.y, p.z);
                shortest = baseline == null ? -1f : baseline(p);
            }
            if (e.Type == EventType.SessionEnd) FinishRoute(e.TimeSeconds);
            Write(e);
            if (e.Type == EventType.SessionStart && sampler != null) FlushPoints();
        }

        private void Write(LogEvent e)
        {
            _w.WriteLine(string.Join(",",
                _sessionId,
                e.TimeSeconds.ToString("F3", CultureInfo.InvariantCulture),
                e.Type,
                Escape(e.Actor),
                Escape(e.Payload)));
        }

        public void EndSession(SessionSummary s)
        {
            Log(new LogEvent(s.DurationSeconds, EventType.SessionEnd, "summary", $"evacuated={s.AgentsEvacuated}/{s.AgentsTotal}"));
            Dispose();
        }

        public void Dispose() { sampler = null; _w?.Dispose(); _w = null; }

        private static string Escape(string v) => v != null && v.Contains(",") ? $"\"{v.Replace("\"", "\"\"")}\"" : v ?? "";
    }
}
