using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.SceneManagement;
using EvacAI.Core;
using EvacAI.DataLogging;
using EvacAI.Facade;
using EvacAI.M1Simulation;
using EvacAI.Simulation;

namespace EvacAI.SummaryUI
{
    public sealed partial class TrialView : MonoBehaviour
    {
        BuildingController building;
        SimulationController simulation;
        EvacAIFacade api;
        Transform eye, feet;
        FloorRoutes map;
        AudioSource alarm;
        TextMesh hud;
        string pin="", id="office_fire_01", cue="", seconds="90", message="", cursor;
        readonly List<string> obstacles=new List<string>();
        bool running, held, turnHeld;
        float yaw, began;
        SessionSummary summary;
        SessionRecordPage page;
        Vector2 scroll;
        Core.Scenario selected;
        IReadOnlyList<string> savedIds;
        public bool ReadyForGuest => api && !running && summary==null &&
            !api.IsResearcherAuthenticated && api.HasSelectedScenario;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            OnScene(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }

        static void OnScene(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="Building_SingleFloor" || FindObjectOfType<TrialView>()) return;
            var b=FindObjectOfType<BuildingController>();
            if(b && Camera.main) b.gameObject.AddComponent<TrialView>();
        }

        void Start()
        {
            building=GetComponent<BuildingController>();
            eye=Camera.main.transform;
            feet=new GameObject("Participant").transform;
            feet.SetParent(transform);
            feet.position=building.StartPosition;
            eye.SetParent(feet,false);
            eye.localPosition=Vector3.up*1.6f;
            eye.localRotation=Quaternion.identity;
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
            simulation=gameObject.AddComponent<SimulationController>();
            api=gameObject.AddComponent<EvacAIFacade>();
            api.Connect(simulation,feet);
            alarm=gameObject.AddComponent<AudioSource>();
            var samples=new float[44100];
            for(int i=0;i<samples.Length;i++)
                if(i%14700<10500) samples[i]=.12f*Mathf.Sin(2*Mathf.PI*880*i/44100f);
            alarm.clip=AudioClip.Create("Evacuation alert",samples.Length,1,44100,false);
            alarm.clip.SetData(samples,0);
            hud=Label(eye,new Vector3(0,.26f,1.5f),.028f);
            foreach(var e in building.Exits)
            {
                if(!e) continue;
                if(e.ExitSign) foreach(var text in e.ExitSign.GetComponentsInChildren<TMPro.TMP_Text>()) text.enabled=false;
                var sign=Label(e.transform,Vector3.zero,.13f);
                sign.transform.position=e.Position+Vector3.up*2.15f+(building.StartPosition-e.Position).normalized*.28f;
                var outward=e.Position-building.StartPosition;
                outward.y=0;
                sign.transform.rotation=Quaternion.LookRotation(outward);
                sign.text=e.ExitId;
            }
        }

        static TextMesh Label(Transform parent,Vector3 local,float size)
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

        public bool Begin()
        {
            if(running || api.IsResearcherAuthenticated || summary!=null) return false;
            var active=api.GetActiveScenario();
            if(!active.IsSuccess) { message="Researcher must select a scenario first."; return false; }
            feet.position=building.StartPosition;
            yaw=0;
            feet.rotation=Quaternion.identity;
            var result=api.StartSession();
            if(!result.IsSuccess){message=result.Message;return false;}
            pin="";
            message="";
            selected=active.Value;
            map=new FloorRoutes(building);
            running=true;
            began=Time.time;
            alarm.Play();
            return true;
        }

        public bool Teleport(Vector3 target)
        {
            if(!running || !simulation.IsRunning || simulation.Elapsed>=selected.timeLimitSec) return false;
            target.y=feet.position.y;
            var exit=map.ExitAt(target);
            if(exit) target=new Vector3(exit.Position.x,target.y,exit.Position.z);
            if(!map.Clear(feet.position,target)) return false;
            api.ObserveTeleport();
            feet.position=target;
            api.ObserveTeleport();
            if(exit) simulation.ReachExit(exit.ExitId);
            return true;
        }

        void Update()
        {
            if(running && !simulation.IsRunning)
            {
                running=false;
                alarm.Stop();
                if(marker) marker.SetActive(false);
                summary=api.GetLastSummary();
            }
            var hand=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            hand.TryGetFeatureValue(CommonUsages.triggerButton,out bool trigger);
            bool press=trigger && !held;
            held=trigger;
            if(XRSettings.isDeviceActive)
            {
                eye.localRotation=InputTracking.GetLocalRotation(XRNode.Head);
                var head=InputTracking.GetLocalPosition(XRNode.Head);
                eye.localPosition=head+Vector3.up*(head.y<.6f?1.6f:0);
            }
            if(!running)
            {
                if(XRSettings.isDeviceActive && HeadsetMenu(hand,press)) return;
                if(press && !api.IsResearcherAuthenticated)
                {
                    if(summary!=null) Dismiss(); else Begin();
                }
                if(!XRSettings.isDeviceActive) { hud.text=""; return; }
                if(!running) hud.text=summary!=null?Describe():
                    api.IsResearcherAuthenticated?"Researcher setup":message+"\nA: researcher | Trigger: start\nAim at floor and trigger to move\nTurn with right stick • Reach an EXIT";
                return;
            }
            hand.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis);
            if(Mathf.Abs(axis.x)>.7f && !turnHeld) yaw+=30*Mathf.Sign(axis.x);
            turnHeld=Mathf.Abs(axis.x)>.45f;
            yaw+=Input.GetAxisRaw("Horizontal")*90*Time.deltaTime;
            feet.rotation=Quaternion.Euler(0,yaw,0);
            hud.text=(Time.time-began<4?"EMERGENCY • Evacuate now\n":"")+
                Wrap(selected.informationCue)+"\n"+Mathf.CeilToInt(selected.timeLimitSec-simulation.Elapsed)+" s";
            if(XRSettings.isDeviceActive && hand.TryGetFeatureValue(CommonUsages.devicePosition,out Vector3 pos) &&
                hand.TryGetFeatureValue(CommonUsages.deviceRotation,out Quaternion rot))
            {
                var origin=eye.position+feet.rotation*(pos-InputTracking.GetLocalPosition(XRNode.Head));
                var ray=new Ray(origin,feet.rotation*rot*Vector3.forward);
                if(!marker)
                {
                    marker=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    marker.GetComponent<Collider>().enabled=false;
                    marker.transform.localScale=new Vector3(.3f,.01f,.3f);
                    marker.transform.SetParent(transform);
                }
                bool visible=new Plane(Vector3.up,building.StartPosition).Raycast(ray,out float d) && d<40;
                marker.SetActive(visible);
                if(visible)
                {
                    var point=ray.GetPoint(d);
                    marker.transform.position=point+Vector3.up*.02f;
                    marker.GetComponent<Renderer>().material.color=map.Clear(feet.position,point)?Color.green:Color.red;
                    if(press) Teleport(point);
                }
            }
            else if(Input.GetMouseButtonDown(0)) Aim(Camera.main.ScreenPointToRay(Input.mousePosition));
        }

        void Aim(Ray ray)
        {
            if(new Plane(Vector3.up,building.StartPosition).Raycast(ray,out float d) && d<40)
                Teleport(ray.GetPoint(d));
        }

        static string Wrap(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            for (int i=36; i<text.Length; i+=37) text=text.Insert(i,"\n");
            return text;
        }

        string Describe()
        {
            var s=summary;
            string efficiency=s.Efficiency<0?"N/A":s.Efficiency.ToString("P1");
            var path=s.Route??"";
            if(path.Length>64) path=path.Substring(0,28)+" ... "+path.Substring(path.Length-28);
            return $"{s.Outcome}   {s.ExitReached}\n{s.DurationSeconds:F2} s   {s.Distance:F2} m   Efficiency {efficiency}\n{path}\n"+
                (s.Saved?"":"Save failed\n")+"Trigger to finish";
        }

        void Dismiss()
        {
            api.ClearSummary();
            summary=null;
            message="";
        }

        void OnGUI()
        {
            if(!api || running || XRSettings.isDeviceActive) return;
            GUILayout.BeginArea(new Rect(18,18,Mathf.Min(465,Screen.width-36),Screen.height-36),GUI.skin.box);
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("EVACAI   /   SINGLE FLOOR");
            if(summary!=null)
            {
                GUILayout.Label(Describe().Replace("Trigger to finish",""));
                GUILayout.Label(summary.Route);
                if(GUILayout.Button("Finish and clear summary")) Dismiss();
            }
            else if(!api.IsResearcherAuthenticated)
            {
                GUILayout.Label("Click the floor to teleport. Turn with A / D. Reach an exit.");
                if(ReadyForGuest)
                {
                    if(GUILayout.Button("Start as guest")) Begin();
                }
                else GUILayout.Label("Waiting for a researcher to select a scenario.");
#if UNITY_EDITOR
                if(!api.HasEditorPin)
                {
                    GUILayout.Space(12);
                    GUILayout.Label("First use on this computer • Set a researcher PIN (6–12 digits).");
                    if(GUILayout.Button("Open PIN setup"))
                        api.OpenEditorPinSetup();
                    GUILayout.EndScrollView();
                    GUILayout.EndArea();
                    return;
                }
#endif
                GUILayout.Space(16);
                GUILayout.Label("Researcher PIN");
                pin=GUILayout.PasswordField(pin,'*',12);
                if(GUILayout.Button("Unlock researcher tools"))
                {
                    var r=api.Login(pin);
                    pin="";
                    savedIds=r.IsSuccess?api.GetScenarios():null;
                    message=r.IsSuccess?"":r.Message;
                }
                if(api.LockoutRemainingSeconds>0) GUILayout.Label($"Locked for {api.LockoutRemainingSeconds} s");
            }
            else Tools();
            GUILayout.Label(message);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Tools()
        {
            if(GUILayout.Button("Log out and hand over to participant"))
            {
                api.Logout(); page=null; cursor=null; message=""; pin="";
                savedIds=null; scroll=Vector2.zero; return;
            }
            GUILayout.Label("Saved scenarios");
            if(savedIds==null || savedIds.Count==0)
                GUILayout.Label("Create a scenario below, then select it for the next guest.");
            else foreach(var name in savedIds)
                if(GUILayout.Button("Select  /  "+name)) { id=name; SelectForGuest(); }
            GUILayout.Space(12);
            GUILayout.Label("Scenario ID");
            id=GUILayout.TextField(id,64);
            GUILayout.Label("Information cue");
            cue=GUILayout.TextField(cue,120);
            GUILayout.Label("Time limit in seconds");
            seconds=GUILayout.TextField(seconds,6);
            foreach(var slot in building.ObstacleSlots)
            {
                bool old=obstacles.Contains(slot.name);
                if(GUILayout.Toggle(old,slot.name)!=old)
                {
                    if(old) obstacles.Remove(slot.name); else obstacles.Add(slot.name);
                }
            }
            if(int.TryParse(seconds,out int n) && n>0)
            {
                if(GUILayout.Button("Create scenario"))
                {
                    var created=api.CreateScenario(new Core.Scenario {scenarioId=id,timeLimitSec=n,
                        informationCue=cue,enabledObstacles=obstacles.ToArray()});
                    Report(created);
                    if(created.IsSuccess) { savedIds=api.GetScenarios(); message="Created. Select it before handover."; }
                }
                if(GUILayout.Button("Update existing scenario"))
                    Report(api.ConfigureScenario(id,obstacles.ToArray(),cue,n));
            }
            if(GUILayout.Button("Select scenario for next guest"))
                SelectForGuest();
            if(GUILayout.Button("Refresh list")) savedIds=api.GetScenarios();
            if(GUILayout.Button("Show saved records")) Load(null);
            if(page==null) return;
            foreach(var r in page.Items)
            {
                GUILayout.Label($"{r.Timestamp}   {r.ScenarioId}   {r.Outcome}   {r.Integrity}");
                GUILayout.BeginHorizontal();
                foreach(ExportFormat format in Enum.GetValues(typeof(ExportFormat)))
                    if(r.CanExport && GUILayout.Button("Export "+format))
                    {
                        var result=api.ExportSessionData(format,new[]{r.SessionId});
                        message=result.IsSuccess?result.Value.Directory:result.Message;
                    }
                GUILayout.EndHorizontal();
            }
            if(!string.IsNullOrEmpty(cursor) && GUILayout.Button("Next page")) Load(cursor);
        }

        void SelectForGuest()
        {
            var r=api.SelectScenario(id);
            if(!r.IsSuccess) { message=r.Message; return; }
            cue=r.Value.informationCue;
            seconds=r.Value.timeLimitSec.ToString();
            obstacles.Clear();
            obstacles.AddRange(r.Value.enabledObstacles);
            message="Selected "+id+". Log out to hand over.";
        }

        void Load(string next)
        {
            var r=api.ListSessionRecords(null,10,next);
            Report(r);
            page=r.Value;
            cursor=page?.NextCursor;
        }

        void Report(FacadeResult r) {message=r.IsSuccess?"Saved / selected":r.Message;}
    }
}
