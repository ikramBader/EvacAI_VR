using EventType = EvacAI.Core.EventType;
using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using EvacAI.Core;
using EventType = EvacAI.Core.EventType;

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

        public void Dispose() { _w?.Dispose(); _w = null; }

        private static string Escape(string v) => v != null && v.Contains(",") ? $"\"{v.Replace("\"", "\"\"")}\"" : v ?? "";
    }
}
