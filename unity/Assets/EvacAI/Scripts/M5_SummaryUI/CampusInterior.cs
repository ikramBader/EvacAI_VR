using System.Collections.Generic;
using UnityEngine;
using EvacAI.M1Simulation;

namespace EvacAI.SummaryUI
{
    // Fixed 30 x 20 m plan. Visual geometry has no physics components.
    public sealed class CampusInterior : MonoBehaviour
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();
        Mesh mesh;
        Material finish, lettering;
        Font atlas;
        Transform root;
        const int Ink=0x203642, Teal=0x006963, Oak=0xc88e56, Chalk=0xf5f4e9,
            Steel=0x617581, Mint=0x70e4ce, Fire=0xbd382f, Glass=0x859ea6;
        static Color Tint(int hex) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);

        public void Install(BuildingController building)
        {
            var shader=Resources.Load<Shader>("EvacCampus");
            if (!shader) { Debug.LogError("Missing campus finish shader"); return; }
            lettering=new Material(Resources.Load<Shader>("EvacSign"));
            atlas=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RefreshFont(atlas);
            Font.textureRebuilt+=RefreshFont;
            root=new GameObject("Campus • Level 01").transform;
            root.SetParent(transform,false);
            var geo=building.transform.Find("Static_Geometry");
            if(!geo) { Debug.LogError("Missing fixed floor geometry"); return; }
            foreach(var r in geo.GetComponentsInChildren<MeshRenderer>())
            {
                var b=r.bounds;
                // Replace only the visible surface, retaining the original route boundaries.
                r.enabled=false;
                if(r.name=="Floor") continue;
                if(b.center.x>29.9f && b.size.z>1) continue;
                Box(b.center,b.size,0xeeeade);
                if(b.min.y>.1f) continue;
                var s=b.size;
                s.x+=.014f; s.z+=.014f;
                Box(new Vector3(b.center.x,.48f,b.center.z),new Vector3(s.x,.96f,s.z),0x95b8b4);
                Band(b,.075f,.15f,Ink);
                Band(b,.99f,.06f,Teal);
                Band(b,2.94f,.12f,Steel);
            }
            FloorAndLights();
            Seminar(13,1);
            Seminar(7,-1);
            Board();
            Offices();
            foreach(var exit in building.Exits)
            {
                var outward=exit.transform.forward;
                var pos=exit.Position-outward*.17f+Vector3.up*2.74f;
                var horizontal=Mathf.Abs(outward.z)>.5f;
                Box(pos,horizontal?new Vector3(1.82f,.43f,.07f):new Vector3(.07f,.43f,1.82f),0x008453);
                Text(exit.ExitId,pos-outward*.05f,outward,.19f);
                // A bright courtyard beyond the threshold.
                Box(exit.Position+outward*2+Vector3.up*1.5f,horizontal?new Vector3(9,4,.1f):new Vector3(.1f,4,9),0xcde9ed);
                var tangent=exit.transform.right;
                for(int n=-1;n<=1;n+=2)
                {
                    var jamb=exit.Position+tangent*n*1.19f;
                    Box(jamb+Vector3.up*1.25f,horizontal?new Vector3(.1f,2.5f,.35f):new Vector3(.35f,2.5f,.1f),Ink);
                }
                Box(exit.Position+outward+Vector3.down*.03f,horizontal?new Vector3(8,.06f,2):new Vector3(2,.06f,8),0xc4c7bf);
                Box(exit.Position+outward*1.9f+Vector3.up*.34f,horizontal?new Vector3(9,.68f,.1f):new Vector3(.1f,.68f,9),0x729b71);
            }
            mesh=new Mesh {name="Campus surfaces",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0);
            mesh.RecalculateBounds(); mesh.UploadMeshData(true);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            finish=new Material(shader);
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish;
            vertices.Clear(); colors.Clear(); triangles.Clear();
            vertices.TrimExcess(); colors.TrimExcess(); triangles.TrimExcess();
        }

        void Band(Bounds b,float y,float h,int color)
        {
            Box(new Vector3(b.center.x,y,b.center.z),new Vector3(b.size.x+.028f,h,b.size.z+.028f),color);
        }

        void FloorAndLights()
        {
            B(15,-.055f,10,30,.1f,20,0x9da6a7);
            B(15,3.08f,10,30,.1f,20,0x879599);
            for(int x=0;x<30;x++) for(int z=0;z<20;z++)
            {
                int tile=(x*17+z*31)%5;
                B(x+.5f,-.02f,z+.5f,.994f,.04f,.994f,0xd0cdc1+tile*0x020202);
                B(x+.5f,3.03f,z+.5f,.987f,.06f,.987f,0xe3e6e2);
            }
            for(int x=1;x<30;x+=3) for(int z=1;z<20;z+=4)
            {
                B(x+.5f,2.975f,z+.5f,.89f,.05f,.56f,Steel);
                B(x+.5f,2.942f,z+.5f,.81f,.02f,.48f,0xffffff);
            }
            foreach(float x in new[]{14.12f,15.88f})
                B(x,.004f,10,.055f,.007f,8,Teal);
            foreach(float z in new[]{6f,14f})
                B(15,.004f,z,20,.007f,.055f,Teal);
        }

        void Seminar(float z,int side)
        {
            var dir=Vector3.forward*side;
            foreach(float x in new[]{14.16f,15.84f})
            {
                B(x,1.25f,z,.1f,2.5f,.32f,Ink);
                B(x,1.25f,z-side*.17f,.055f,2.5f,.025f,Oak);
            }
            B(15,2.55f,z,1.8f,.13f,.32f,Ink);
            B(15,2.78f,z,2.7f,.32f,.3f,Teal);
            Text(side==1?"NORTH   /   01":"SOUTH   /   01",new Vector3(15,2.78f,z-side*.17f),dir,.105f);
            Text("SEMINAR   101",new Vector3(15,2.78f,z+side*.17f),-dir,.105f);
            float panel=z-side*.14f;
            float right=15+side*2.85f;
            B(right,1.58f,panel,3.66f,2.72f,.06f,0x7e5238);
            for(int i=0;i<30;i++)
                B(right-1.74f+i*.12f,1.58f,panel-side*.052f,.096f,2.72f,.06f,Oak+(i%3)*0x040302);
            B(right,1.7f,panel-side*.12f,2.36f,1.27f,.07f,Ink);
            B(right,2.23f,panel-side*.163f,2.13f,.03f,.02f,Mint);
            Text("101",new Vector3(right,1.82f,panel-side*.17f),dir,.36f);
            Text("SEMINAR ROOM",new Vector3(right,1.35f,panel-side*.17f),dir,.107f);
            float left=15-side*2.85f;
            B(left,1.64f,panel,2.75f,1.39f,.08f,Ink);
            B(left,1.64f,panel-side*.05f,2.63f,1.27f,.04f,Teal);
            Text("CAMPUS   /   NOTICES",new Vector3(left,2.09f,panel-side*.085f),dir,.1f);
            for(int i=-1;i<=1;i++)
            {
                float x=left+i*.76f;
                B(x,1.55f,panel-side*.09f,.57f,.72f,.025f,i==0?0xffd27d:Chalk);
                for(int j=0;j<5;j++) B(x,1.76f-j*.092f,panel-side*.11f,.38f-j*.025f,.024f,.01f,Steel);
            }
        }

        void Board()
        {
            B(10.15f,1.6f,10,.09f,1.55f,4.5f,Ink);
            B(10.21f,1.6f,10,.04f,1.44f,4.37f,0x255354);
            Text("SCHOOL OF ENGINEERING",new Vector3(10.25f,1.82f,10),Vector3.left,.16f);
            Text("LEVEL  01    /    CAMPUS WEST",new Vector3(10.25f,1.39f,10),Vector3.left,.09f);
            B(19.86f,2.54f,10,.1f,.08f,1.77f,Ink);
            foreach(float z in new[]{9.17f,10.83f}) B(19.86f,1.25f,z,.1f,2.5f,.075f,Ink);
            B(19.87f,1.25f,10,.07f,2.5f,1.6f,Oak);
            B(19.82f,1.6f,10,.05f,.34f,1.14f,Fire);
            Text("CLOSED",new Vector3(19.78f,1.6f,10),Vector3.right,.13f);
            B(19.79f,1.03f,10.56f,.13f,.06f,.25f,Steel);
            B(19.84f,1.23f,11.75f,.12f,1.12f,.72f,Fire);
            Text("FIRE",new Vector3(19.76f,1.46f,11.75f),Vector3.right,.12f);
            B(19.76f,1.1f,11.75f,.05f,.3f,.08f,Chalk);
            B(19.76f,1.1f,11.75f,.05f,.08f,.3f,Chalk);
        }

        void Offices()
        {
            // Window bays are outside the walkable perimeter, behind its original collider.
            B(32,-.05f,10,4,.1f,20,0xa4b4b3);
            B(32,3.05f,10,4,.1f,20,Chalk);
            B(34,1.5f,10,.12f,3,20,0xcadbd9);
            for(int i=0;i<=4;i++) B(32,1.5f,i*5,4.2f,3,.16f,Ink);
            for(int i=0;i<4;i++)
            {
                float z=2.5f+i*5;
                B(30,.41f,z,.2f,.82f,5,Teal);
                B(30,2.73f,z,.2f,.54f,5,Ink);
                B(30,.84f,z,.32f,.08f,5,Oak);
                B(30,1.5f,z+1.72f,.22f,3,1.34f,Oak);
                B(29.87f,1.61f,z+1.72f,.06f,.39f,.99f,Ink);
                Text((102+i).ToString(),new Vector3(29.82f,1.61f,z+1.72f),Vector3.right,.17f);
                Text(i%2==0?"FACULTY OFFICE":"COMPUTER LAB",new Vector3(29.87f,2.72f,z),Vector3.right,.15f);
                for(int n=0;n<4;n++) B(30,1.66f,z-2.4f+n*1.14f,.15f,1.67f,.055f,Steel);
                B(29.85f,1.01f,z+2.06f,.12f,.055f,.22f,Ink);
                B(30,1.18f,z-.7f,.05f,.052f,3.4f,Glass);
                B(33.85f,1.74f,z,.1f,1.15f,3.4f,Teal);
                B(32,2.93f,z,.7f,.1f,2,0xffffff);
                for(int j=0;j<2;j++)
                {
                    float t=z-1.46f+j*1.88f;
                    B(32,.78f,t,.86f,.09f,1.68f,Oak);
                    foreach(float k in new[]{-.68f,.68f}) B(32,.39f,t+k,.61f,.78f,.075f,Steel);
                    B(32,1.02f,t,.06f,.42f,.11f,Ink);
                    B(32,1.28f,t,.09f,.54f,.92f,Ink);
                    B(31.94f,1.28f,t,.04f,.47f,.85f,Glass);
                    B(32.76f,.53f,t,.53f,.11f,.56f,Teal);
                    B(33, .86f,t,.09f,.63f,.56f,Teal);
                    B(32.76f,.28f,t,.09f,.56f,.09f,Steel);
                }
            }
        }

        void Text(string value,Vector3 point,Vector3 facing,float height)
        {
            var label=TrialSceneSetup.Label(root,Vector3.zero,height*.83f);
            label.transform.SetPositionAndRotation(point,Quaternion.LookRotation(facing));
            label.GetComponent<MeshRenderer>().sharedMaterial=lettering;
            label.text=value;
        }
        void B(float x,float y,float z,float w,float h,float d,int color)
            => Box(new Vector3(x,y,z),new Vector3(w,h,d),color);

        void Box(Vector3 center,Vector3 size,int color)
        {
            var c=Tint(color);
            var x=Vector3.right*size.x*.5f;
            var y=Vector3.up*size.y*.5f;
            var z=Vector3.forward*size.z*.5f;
            Face(center+x,z,y,c*.81f); Face(center-x,z,y,c*.89f);
            Face(center+y,x,z,c); Face(center-y,x,z,c*.94f);
            Face(center+z,x,y,c*.84f); Face(center-z,x,y,c*.96f);
        }
        void Face(Vector3 p,Vector3 a,Vector3 b,Color color)
        {
            int n=vertices.Count;
            vertices.Add(p-a-b); vertices.Add(p+a-b); vertices.Add(p+a+b); vertices.Add(p-a+b);
            for(int i=0;i<4;i++) colors.Add(color);
            triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
            triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
        }
        void RefreshFont(Font font)
        {
            if(font==atlas && lettering) lettering.mainTexture=font.material.mainTexture;
        }
        void OnDestroy()
        {
            Font.textureRebuilt-=RefreshFont;
            if(lettering) Destroy(lettering);
            if(mesh) Destroy(mesh);
            if(finish) Destroy(finish);
        }
    }
}
