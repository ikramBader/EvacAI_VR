using UnityEngine;
using EvacAI.M1Simulation;
using EvacAI.Simulation;

namespace EvacAI.SummaryUI
{
    internal static class TrialSceneSetup
    {
        internal static void BindObstacles(BuildingController building)
        {
            foreach(var slot in building.ObstacleSlots)
            {
                if(!slot || slot.GetComponent<ObstacleSlot>()) continue;
                var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
                item.transform.SetParent(slot,false);
                item.transform.localPosition=Vector3.up*.7f;
                item.transform.localScale=new Vector3(1.4f,1.4f,1.4f);
                item.GetComponent<Renderer>().material.color=new Color(.95f,.34f,.08f);
                item.SetActive(false);
                slot.gameObject.AddComponent<ObstacleSlot>().Bind(slot.name,item);
            }
        }

        internal static void CreateFeedback(GameObject gameObject, BuildingController building,
            Transform eye, out AudioSource alarm, out HeadsetPanel hud)
        {
            alarm=gameObject.AddComponent<AudioSource>();
            var samples=new float[44100];
            for(int i=0;i<samples.Length;i++)
                if(i%14700<10500) samples[i]=.12f*Mathf.Sin(2*Mathf.PI*880*i/44100f);
            alarm.clip=AudioClip.Create("Evacuation alert",samples.Length,1,44100,false);
            alarm.clip.SetData(samples,0);
            hud=new GameObject("EvacAI headset panel").AddComponent<HeadsetPanel>();
            hud.transform.SetParent(eye,false);
            hud.Initialize();
            foreach(var exit in building.Exits)
                if(exit && exit.ExitSign)
                    foreach(var r in exit.ExitSign.GetComponentsInChildren<Renderer>()) r.enabled=false;
        }

        internal static TextMesh Label(Transform parent,Vector3 local,float size)
        {
            var t=new GameObject("EvacAI label").AddComponent<TextMesh>();
            t.transform.SetParent(parent,false);
            t.transform.localPosition=local;
            t.anchor=TextAnchor.MiddleCenter;
            t.alignment=TextAlignment.Center;
            t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.GetComponent<MeshRenderer>().sharedMaterial=t.font.material;
            t.richText=false;
            t.fontSize=64;
            t.characterSize=size*.17f;
            t.color=Color.white;
            return t;
        }

    }
}
