using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using EvacAI.Core;
using UnityEngine;
using EventType = EvacAI.Core.EventType;

namespace EvacAI.DataLogging
{
    public sealed class TrialLogger : IEventLogger
    {
        readonly string directory;
        readonly Func<Vector3> position;
        readonly Func<Vector3,float> baseline;
        readonly int revision;
        readonly float limit;
        SessionRecordData data;
        PositionSampler sampler;
        float start, last;
        bool ended;

        public TrialLogger(Func<Vector3> position, Func<Vector3,float> baseline,
            int revision, float limit, string directory = null)
        {
            this.directory = directory ?? Path.Combine(Application.persistentDataPath,"EvacAI","sessions");
            this.position = position;
            this.baseline = baseline;
            this.revision = revision;
            this.limit = limit;
        }

        public string BeginSession(string scenarioId, string ignored)
        {
            data = new SessionRecordData {
                schemaVersion="1.0", sessionId=Guid.NewGuid().ToString("D"),
                timestamp=DateTime.UtcNow.ToString("o"), scenarioId=scenarioId,
                scenarioRevision=revision, exitReached="none", outcome="Aborted"
            };
            var p = position();
            sampler = new PositionSampler(p.x,p.y,p.z);
            data.shortestPathLengthM = baseline(p);
            start = Time.time;
            return data.sessionId;
        }

        public void SampleFrame() => Observe(Time.time-start);

        void Observe(float t)
        {
            if (ended || sampler == null) return;
            var p = position();
            last = Mathf.Clamp(t,last,limit);
            sampler.Observe(last,p.x,p.y,p.z);
        }

        public void Log(LogEvent e)
        {
            if (ended) return;
            if (e.Type == EventType.ExitReached && e.Actor == "participant" &&
                e.TimeSeconds < limit && data.exitReached == "none" && !string.IsNullOrEmpty(e.Payload))
            {
                data.exitReached=e.Payload;
                data.outcome="Completed";
                Observe(e.TimeSeconds);
                ended=true;
            }
            if (e.Type == EventType.SessionEnd)
            {
                Observe(e.TimeSeconds);
                ended=true;
            }
        }

        public void EndSession(SessionSummary summary)
        {
            if (sampler == null) return;
            Observe(summary.DurationSeconds);
            ended=true;
            sampler.WriteTo(data,data.shortestPathLengthM);
            sampler=null;
            if (data.shortestPathLengthM < 0) throw new InvalidOperationException("No reachable exit");
            summary.SessionId=data.sessionId;
            summary.DurationSeconds=data.completionTimeSec;
            summary.Outcome=data.outcome;
            summary.ExitReached=data.exitReached;
            summary.Distance=data.actualPathLengthM;
            summary.Efficiency=data.pathEfficiency;
            summary.Route=string.Join(" > ", Array.ConvertAll(data.route,
                p => $"({p.x:0.#},{p.z:0.#})"));
            if (data.outcome=="Aborted" && last<limit)
                throw new InvalidOperationException("Early cancellation is not a timed trial.");
            var text=JsonUtility.ToJson(data);
            if (data.pathEfficiency < 0)
                text=Regex.Replace(text, @"(""pathEfficiency""\s*:\s*)-1(?:\.0+)?", "$1null");
            Save(directory,data.sessionId,Encoding.UTF8.GetBytes(text));
            summary.Saved=true;
        }

        static void Save(string dir,string id,byte[] bytes)
        {
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,id), temp=path+"."+Guid.NewGuid().ToString("N");
            string hash=path+".sha256", json=path+".json";
            bool staged=false;
            try
            {
                File.WriteAllBytes(temp,bytes);
                File.WriteAllText(temp+".hash",SessionRecordRepository.Sha256Hex(bytes),Encoding.ASCII);
                File.Move(temp+".hash",hash);
                staged=true;
                File.Move(temp,json);
                staged=false;
            }
            finally
            {
                if (staged) File.Delete(hash);
                File.Delete(temp);
                File.Delete(temp+".hash");
            }
            foreach (string file in new[]{hash,json})
            {
                try { File.SetAttributes(file,File.GetAttributes(file)|FileAttributes.ReadOnly); }
                catch (Exception e) { Debug.LogWarning(e.Message); }
            }
        }
        public void Dispose() { sampler=null; }
    }
}
