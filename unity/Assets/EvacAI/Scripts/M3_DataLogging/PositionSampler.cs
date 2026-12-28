using System;
using System.Collections.Generic;

namespace EvacAI.DataLogging
{
    // Positions are in metres. Keep height for replay, but measure travel on XZ.
    public sealed class PositionSampler
    {
        private readonly List<RoutePointData> route = new List<RoutePointData>();
        public int Count { get { return route.Count; } }
        public RoutePointData this[int index] { get { return route[index]; } }
        private float time, x, y, z;
        private double distance;

        public PositionSampler(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            route.Add(new RoutePointData { t = 0, x = x, y = y, z = z });
        }

        public void Observe(float seconds, float px, float py, float pz)
        {
            if (seconds < time || float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException("seconds");

            // Recover integer-second boundaries even across dropped frames.
            while (route.Count <= seconds)
            {
                float f = (route.Count - time) / (seconds - time);
                route.Add(new RoutePointData {
                    t = route.Count, x = x + f * (px - x),
                    y = y + f * (py - y), z = z + f * (pz - z)
                });
            }

            // Accumulate each frame so turns between samples are not lost.
            double dx = px - x, dz = pz - z;
            distance += Math.Sqrt(dx * dx + dz * dz);
            x = px;
            y = py;
            z = pz;
            time = seconds;
        }

        public void WriteTo(SessionRecordData record, float shortestMetres)
        {
            record.route = route.ToArray();
            record.completionTimeSec = time;
            record.actualPathLengthM = (float)distance;
            record.shortestPathLengthM = shortestMetres;
            record.pathEfficiency = distance > 0 && shortestMetres >= 0 && shortestMetres <= distance + 0.001
                ? Math.Min(1f, (float)(shortestMetres / distance)) : -1f;
        }
    }
}
