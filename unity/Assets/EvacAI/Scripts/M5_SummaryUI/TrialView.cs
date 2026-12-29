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
        HeadsetPanel hud;
        bool resultBackHeld;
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
            gameObject.AddComponent<CampusInterior>().Install(building);
            TrialSceneSetup.BindObstacles(building);
            simulation=gameObject.AddComponent<SimulationController>();
            api=gameObject.AddComponent<EvacAIFacade>();
            api.Connect(simulation,feet);
            TrialSceneSetup.CreateFeedback(gameObject,building,eye,out alarm,out hud);
        }

        public bool Begin()
        {
            if(running || api.IsResearcherAuthenticated || summary!=null) return false;
            var active=api.GetActiveScenario();
            if(!active.IsSuccess) { message="Researcher must select a scenario first."; return false; }
            feet.position=building.StartPosition;
            stepHeld=true; // Require neutral after starting.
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

        bool stepHeld;

        // One short teleport per stick deflection, projected onto the floor.
        public bool StepFromStick(Vector2 stick, Vector3 gaze)
        {
            if (stick.sqrMagnitude < .16f) stepHeld = false;
            if (!running || stepHeld || Mathf.Abs(stick.y) < .7f ||
                Mathf.Abs(stick.x) >= Mathf.Abs(stick.y)) return false;
            stepHeld = true;
            var forward = Vector3.ProjectOnPlane(gaze, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = feet.forward;
            return Teleport(feet.position + forward.normalized * Mathf.Sign(stick.y));
        }

        // Desktop only. Reuse the validated movement path and distance logging.
        public bool WalkDesktop(float direction, float deltaSeconds)
        {
            if (!running || XRSettings.isDeviceActive || direction == 0 || deltaSeconds <= 0)
                return false;
            const float speed = 2.4f;
            float step = Mathf.Clamp(direction, -1f, 1f) * speed * Mathf.Min(deltaSeconds, .1f);
            return Teleport(feet.position + feet.forward * step);
        }

        void Update()
        {
            if(running && !simulation.IsRunning)
            {
                running=false;
                alarm.Stop();
                if(marker) marker.SetActive(false);
                summary=api.GetLastSummary();
                resultBackHeld=true;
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
                if(XRSettings.isDeviceActive && summary!=null)
                {
                    hand.TryGetFeatureValue(CommonUsages.secondaryButton,out bool back);
                    if(back && !resultBackHeld)
                    {
                        Dismiss();
                        backDown=true;
                        hud.Show("");
                    }
                    else hud.Show(TrialSummaryText.Format(summary,true));
                    resultBackHeld=back;
                    return;
                }
                if(XRSettings.isDeviceActive && HeadsetMenu(hand,press)) return;
                if(press && !api.IsResearcherAuthenticated)
                {
                    if(summary!=null) Dismiss(); else Begin();
                }
                if(!XRSettings.isDeviceActive) { hud.Show(""); return; }
                if(!running) hud.Show(
                    api.IsResearcherAuthenticated?"Researcher setup":message+"\nEVACAI CAMPUS  "+Application.version+"\nA: researcher | Trigger: start\nLeft stick: step forward / back\nRight: aim + trigger / stick to turn");
                else hud.Show("");
                return;
            }
            hand.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis);
            if(Mathf.Abs(axis.x)>.7f && !turnHeld) yaw+=30*Mathf.Sign(axis.x);
            turnHeld=Mathf.Abs(axis.x)>.45f;
            yaw+=Input.GetAxisRaw("Horizontal")*90*Time.deltaTime;
            feet.rotation=Quaternion.Euler(0,yaw,0);
            if(!XRSettings.isDeviceActive)
            {
                hud.Show("");
                if(Input.GetMouseButtonDown(0)) Aim(Camera.main.ScreenPointToRay(Input.mousePosition));
                else
                {
                    int forward=Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0;
                    int back=Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0;
                    WalkDesktop(forward-back,Time.deltaTime);
                }
                return;
            }
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (!press && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick) &&
                StepFromStick(stick, eye.forward)) return;
            hud.Show((Time.time-began<4?"EMERGENCY • Evacuate now\n":"")+
                Wrap(selected.informationCue)+"\n"+Mathf.CeilToInt(selected.timeLimitSec-simulation.Elapsed)+" s", true);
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

        void Dismiss()
        {
            api.ClearSummary();
            summary=null;
            message="";
        }

        CampusPanel desktopPanel;
        void OnDestroy() => desktopPanel?.Dispose();

        void OnGUI()
        {
            if(!api || XRSettings.isDeviceActive) return;
            if(desktopPanel==null) desktopPanel=new CampusPanel();
            if(running)
            {
                desktopPanel.ShowTrial(selected.informationCue,
                    Mathf.Max(0,Mathf.CeilToInt(selected.timeLimitSec-simulation.Elapsed)),Time.time-began<4);
                return;
            }
            desktopPanel.Begin(summary!=null?"Session results":api.IsResearcherAuthenticated?
                "Researcher workspace":ReadyForGuest?"Ready to evacuate":"Evacuation training",
                api.IsResearcherAuthenticated || summary!=null);
            scroll=GUILayout.BeginScrollView(scroll);
            if(summary!=null)
            {
                GUILayout.Label(TrialSummaryText.Format(summary,false),desktopPanel.label);
                if(GUILayout.Button("Finish and clear summary",desktopPanel.primary)) Dismiss();
            }
            else if(!api.IsResearcherAuthenticated)
            {
                GUILayout.Label("W / S or Up / Down to move. A / D to turn. Click the floor to teleport.",desktopPanel.label);
                if(ReadyForGuest)
                {
                    if(GUILayout.Button("Start as guest",desktopPanel.primary)) Begin();
                }
                else GUILayout.Label("Waiting for a researcher to select a scenario.",desktopPanel.label);
#if UNITY_EDITOR
                if(!api.HasEditorPin)
                {
                    GUILayout.Space(12);
                    GUILayout.Label("First use on this computer • Set a researcher PIN (6–12 digits).",desktopPanel.label);
                    if(GUILayout.Button("Open PIN setup",desktopPanel.primary))
                        api.OpenEditorPinSetup();
                    GUILayout.EndScrollView();
                    GUILayout.EndArea();
                    return;
                }
#endif
                GUILayout.Space(16);
                GUILayout.Label("Researcher PIN",desktopPanel.label);
                pin=GUILayout.PasswordField(pin,'*',12,desktopPanel.field);
                if(GUILayout.Button("Unlock researcher tools",desktopPanel.button))
                {
                    var r=api.Login(pin);
                    pin="";
                    savedIds=r.IsSuccess?api.GetScenarios():null;
                    message=r.IsSuccess?"":r.Message;
                }
                if(api.LockoutRemainingSeconds>0) GUILayout.Label($"Locked for {api.LockoutRemainingSeconds} s",desktopPanel.label);
            }
            else Tools();
            if(!string.IsNullOrEmpty(message)) GUILayout.Label(message,desktopPanel.tag);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Tools()
        {
            if(GUILayout.Button(api.HasSelectedScenario ? "Log out and hand over to participant" : "Log out",desktopPanel.button))
            {
                api.Logout(); page=null; cursor=null; message=""; pin="";
                savedIds=null; scroll=Vector2.zero; return;
            }
            GUILayout.Label("SAVED SCENARIOS",desktopPanel.tag);
            if(!api.HasSelectedScenario)
                GUILayout.Label("Select a saved scenario before handing over to a guest.",desktopPanel.label);
            if(savedIds==null || savedIds.Count==0)
                GUILayout.Label("Create a scenario below, then select it for the next guest.",desktopPanel.label);
            else foreach(var name in savedIds)
                if(GUILayout.Button("Select  /  "+name,desktopPanel.button)) { id=name; SelectForGuest(); }
            GUILayout.Space(12);
            GUILayout.Label("SCENARIO DETAILS",desktopPanel.tag);
            GUILayout.Label("Scenario ID",desktopPanel.label);
            id=GUILayout.TextField(id,64,desktopPanel.field);
            GUILayout.Label("Information cue",desktopPanel.label);
            cue=GUILayout.TextField(cue,120,desktopPanel.field);
            GUILayout.Label("Time limit in seconds",desktopPanel.label);
            seconds=GUILayout.TextField(seconds,6,desktopPanel.field);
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
                if(GUILayout.Button("Create scenario",desktopPanel.primary))
                {
                    var created=api.CreateScenario(new Core.Scenario {scenarioId=id,timeLimitSec=n,
                        informationCue=cue,enabledObstacles=obstacles.ToArray()});
                    Report(created);
                    if(created.IsSuccess) { savedIds=api.GetScenarios(); message="Created. Select it before handover."; }
                }
                if(GUILayout.Button("Update existing scenario",desktopPanel.button))
                {
                    var updated=api.ConfigureScenario(id,obstacles.ToArray(),cue,n);
                    message=updated.IsSuccess?"Saved changes to "+id:updated.Message;
                }
            }
            else GUILayout.Label("Enter a positive whole number of seconds.",desktopPanel.label);
            if(GUILayout.Button("Select scenario for next guest",desktopPanel.primary))
                SelectForGuest();
            if(GUILayout.Button("Refresh list",desktopPanel.button)) savedIds=api.GetScenarios();
            if(GUILayout.Button("Show saved records",desktopPanel.button)) Load(null);
            if(page==null) return;
            foreach(var r in page.Items)
            {
                GUILayout.Label($"{r.Timestamp}   {r.ScenarioId}   {r.Outcome}   {r.Integrity}",desktopPanel.label);
                GUILayout.BeginHorizontal();
                foreach(ExportFormat format in Enum.GetValues(typeof(ExportFormat)))
                    if(r.CanExport && GUILayout.Button("Export "+format,desktopPanel.button))
                    {
                        var result=api.ExportSessionData(format,new[]{r.SessionId});
                        message=result.IsSuccess?result.Value.Directory:result.Message;
                    }
                GUILayout.EndHorizontal();
            }
            if(!string.IsNullOrEmpty(cursor) && GUILayout.Button("Next page",desktopPanel.button)) Load(cursor);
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
