using System.Collections.Generic;
using UnityEngine;
using EvacAI.M1Simulation;

namespace EvacAI.Simulation
{
    // The fixed floor uses axis-aligned box walls. Use the same expanded
    // footprints for line of travel and the shortest-path visibility graph.
    public sealed class FloorRoutes
    {
        readonly List<Bounds> walls = new List<Bounds>();
        readonly List<Vector3> nodes = new List<Vector3>();
        readonly Bounds floor;
        readonly BuildingController building;

        public FloorRoutes(BuildingController building)
        {
            this.building=building;
            foreach (var box in building.GetComponentsInChildren<BoxCollider>())
            {
                if (!box.enabled || box.isTrigger) continue;
                var b=box.bounds;
                if (box.name=="Floor") { floor=b; continue; }
                if (b.min.y>1.9f || b.max.y<.05f) continue;
                b.Expand(new Vector3(.4f,0,.4f));
                walls.Add(b);
                foreach(int x in new[]{-1,1})
                foreach(int z in new[]{-1,1})
                    nodes.Add(new Vector3(b.center.x+x*b.extents.x,0,b.center.z+z*b.extents.z));
            }
            nodes.RemoveAll(p=>!Inside(p));
        }

        bool Inside(Vector3 p) => p.x>=floor.min.x && p.x<=floor.max.x &&
            p.z>=floor.min.z && p.z<=floor.max.z;

        public bool Clear(Vector3 a, Vector3 b)
        {
            if (!Inside(a) || !Inside(b)) return false;
            foreach (var wall in walls)
            {
                var bounds=wall;
                bounds.Expand(new Vector3(-.001f,0,-.001f));
                a.y=b.y=bounds.center.y;
                if (bounds.Contains(a) || bounds.Contains(b)) return false;
                float hit;
                if (bounds.IntersectRay(new Ray(a,b-a),out hit) && hit<(b-a).magnitude)
                    return false;
            }
            return true;
        }

        public BuildingExit ExitAt(Vector3 p)
        {
            foreach(var e in building.Exits)
            {
                if (!e || !e.isActiveAndEnabled) continue;
                var delta=e.Position-p;
                delta.y=0;
                if (delta.magnitude<=.8f && Clear(p,e.Position)) return e;
            }
            return null;
        }

        public static float Shortest(BuildingController building, Vector3 source)
        {
            var map=new FloorRoutes(building);
            var points=map.nodes;
            source.y=0;
            points.Insert(0,source);
            int firstExit=points.Count;
            foreach(var e in building.Exits)
                if(e && e.isActiveAndEnabled) points.Add(new Vector3(e.Position.x,0,e.Position.z));
            var d=new float[points.Count];
            var done=new bool[d.Length];
            for(int i=1;i<d.Length;i++) d[i]=float.PositiveInfinity;
            while(true)
            {
                int u=-1;
                for(int i=0;i<d.Length;i++)
                    if(!done[i] && !float.IsInfinity(d[i]) && (u<0 || d[i]<d[u])) u=i;
                if(u<0) return -1;
                if(u>=firstExit) return d[u];
                done[u]=true;
                for(int i=0;i<d.Length;i++)
                {
                    if(done[i]) continue;
                    float next=d[u]+Vector3.Distance(points[u],points[i]);
                    if(next<d[i] && map.Clear(points[u],points[i])) d[i]=next;
                }
            }
        }
    }
}
