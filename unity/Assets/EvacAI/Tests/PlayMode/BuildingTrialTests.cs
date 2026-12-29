#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using EvacAI.M1Simulation;
using EvacAI.Simulation;
using EvacAI.DataLogging;
using EvacAI.Core;
using System.Collections;
using System.IO;
using EvacAI.Facade;
using EvacAI.Auth;
using EvacAI.Scenario;
using EvacAI.SummaryUI;
using System.Reflection;

public class BuildingTrialTests
{
    [UnityTest]
    public IEnumerator GuestFlowAndResearcherExport()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/EvacAI/Scenes/Building_SingleFloor.unity",new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var trial=Object.FindObjectOfType<TrialView>();
        var api=Object.FindObjectOfType<EvacAIFacade>();
        var dir=Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var auth=new LocalAuthService(new AuthConfigStore(Path.Combine(dir,"auth.json")));
        const string testPin="847216";
        auth.InitializePin(testPin,600000);
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var field=typeof(EvacAIFacade).GetField("_service",flags);
        var old=(FacadeService)field.GetValue(api);
        var environment=(ISessionEnvironment)typeof(FacadeService).GetField("_environment",flags).GetValue(old);
        var sim=Object.FindObjectOfType<SimulationController>();
        var service=new FacadeService(auth,new ScenarioRepository(Path.Combine(dir,"scenarios")),sim,environment,
            ()=> (IEventLogger)typeof(EvacAIFacade).GetMethod("CreateSessionLogger",flags)
                .Invoke(api,null));
        service.Exporter=new ExportService(dir);
        service.Records=new SessionRecordRepository(Path.Combine(dir,"sessions"));
        field.SetValue(api,service);
        typeof(EvacAIFacade).GetField("recordDirectory",flags).SetValue(api,Path.Combine(dir,"sessions"));
        Assert.False(trial.ReadyForGuest);
        Assert.False(trial.Begin());
        var timer=System.Diagnostics.Stopwatch.StartNew();
        Assert.True(api.LoginWithPin(testPin));
        Debug.Log("EV40 PIN ms "+timer.ElapsedMilliseconds);
        var menu=typeof(TrialView).GetField("screen",flags);
        var focus=typeof(TrialView).GetField("index",flags);
        var activate=typeof(TrialView).GetMethod("ActivateCard",flags);
        foreach(int card in new[]{0,1,2})
        {
            menu.SetValue(trial,System.Enum.Parse(menu.FieldType,"Drills"));
            focus.SetValue(trial,card);
            activate.Invoke(trial,null);
            Assert.AreEqual("Ready",menu.GetValue(trial).ToString());
            var active=api.GetActiveScenario().Value;
            Assert.AreEqual(new[]{120,90,60}[card],active.timeLimitSec);
            Assert.AreEqual(card==0?0:1,active.enabledObstacles.Length);
        }
        var before=api.GetActiveScenario().Value.scenarioId;
        Assert.True(api.PreviewScenario("campus_open_practice").IsSuccess);
        Assert.AreEqual(before,api.GetActiveScenario().Value.scenarioId);
        var create=api.CreateScenario(new Scenario{scenarioId="room",timeLimitSec=90,
            enabledObstacles=new[]{"ObstacleSlot_04"},informationCue="Use the north exit"});
        Assert.True(create.IsSuccess,create.Message);
        Assert.True(api.SelectScenario("room").IsSuccess);
        Assert.False(trial.ReadyForGuest);
        Assert.False(trial.Begin());
        api.Logout();
        Assert.True(trial.ReadyForGuest);
        Assert.False(api.PreviewScenario("campus_open_practice").IsSuccess);
        Assert.True(trial.Begin());
        Assert.False(trial.ReadyForGuest);
        var participant=Camera.main.transform.parent;
        Vector3 spawn=participant.position;
        Assert.False(trial.StepFromStick(Vector2.up, Vector3.forward));
        Assert.False(trial.StepFromStick(Vector2.zero, Vector3.forward));
        Assert.True(trial.StepFromStick(Vector2.up, Vector3.forward + Vector3.down));
        Assert.Less(Vector3.Distance(spawn + Vector3.forward,participant.position),.001f);
        Assert.False(trial.StepFromStick(Vector2.up, Vector3.forward));
        Assert.False(trial.StepFromStick(Vector2.zero, Vector3.forward));
        Assert.True(trial.StepFromStick(Vector2.down, Vector3.forward));
        Assert.Less(Vector3.Distance(spawn,participant.position),.001f);
        Assert.True(trial.WalkDesktop(1,.1f));
        Assert.AreEqual(spawn.z+.24f,participant.position.z,.001f);
        Assert.True(trial.WalkDesktop(-1,.1f));
        Assert.Less(Vector3.Distance(spawn,participant.position),.001f);
        participant.rotation=Quaternion.Euler(0,90,0);
        for(int i=0;i<25;i++) trial.WalkDesktop(1,.1f);
        Assert.That(participant.position.x,Is.InRange(19f,19.8f));
        Assert.False(trial.WalkDesktop(1,.1f));
        participant.rotation=Quaternion.identity;
        Assert.True(trial.Teleport(spawn));
        Assert.False(trial.Teleport(new Vector3(23,0,10)));
        Assert.False(trial.Teleport(new Vector3(4,0,5)));
        Assert.True(GameObject.Find("ObstacleSlot_04").transform.GetChild(0).gameObject.activeSelf);
        Assert.True(trial.Teleport(new Vector3(15,0,16)));
        yield return new WaitForSeconds(1.1f);
        timer.Restart();
        Assert.True(trial.Teleport(new Vector3(24,0,19.6f)));
        Debug.Log("EV40 save ms "+timer.ElapsedMilliseconds);
        yield return null;
        var summary=api.GetLastSummary();
        Assert.NotNull(summary);
        Assert.AreSame(summary,typeof(TrialView).GetField("summary",flags).GetValue(trial));
        Debug.Log("EV40 summary ready ms "+timer.ElapsedMilliseconds);
        Assert.False(trial.ReadyForGuest);
        Assert.False(trial.WalkDesktop(1,.1f));
        Assert.True(summary.Saved);
        Assert.AreEqual("EXIT-B",summary.ExitReached);
        var panel=typeof(TrialView).GetField("hud",flags).GetValue(trial);
        panel.GetType().GetMethod("Results",flags).Invoke(panel,new object[]{summary});
        var root=((Component)panel).transform;
        Canvas.ForceUpdateCanvases();
        var resultPage=root.Find("Quest canvas/YOUR RESULTS");
        Assert.NotNull(resultPage);
        Assert.AreEqual(0f,root.localPosition.y,.001f);
        Assert.NotNull(resultPage.Find("TIME"));
        Assert.NotNull(resultPage.Find("DISTANCE"));
        Assert.NotNull(resultPage.Find("EFFICIENCY"));
        Assert.NotNull(resultPage.Find("B     Finish"));
        Assert.True(Resources.Load<Shader>("HeadsetOverlay").isSupported);
        Assert.False(api.ListSessionRecords(null,10,null).IsSuccess);
        api.ClearSummary();
        Assert.IsNull(api.GetLastSummary());
        Assert.True(api.LoginWithPin(testPin));
        var records=api.ListSessionRecords(null,10,null);
        Assert.AreEqual(1,records.Value.TotalCount);
        foreach(var format in new[]{ExportFormat.Json,ExportFormat.Csv})
        {
            var export=api.ExportSessionData(format,new[]{summary.SessionId});
            Assert.True(export.IsSuccess,export.Message);
            foreach(var file in export.Value.Files)
                Assert.True(File.Exists(Path.Combine(export.Value.Directory,file)));
        }
    }

    [UnityTest]
    public IEnumerator BuildingRoutesAndRecords()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/EvacAI/Scenes/Building_SingleFloor.unity",new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var b=Object.FindObjectOfType<BuildingController>();
        Assert.IsTrue(b.Validate().IsValid);
        var campus=b.transform.Find("Campus • Level 01");
        Assert.NotNull(campus);
        Assert.AreEqual(0,campus.GetComponentsInChildren<Collider>().Length);
        Assert.IsTrue(campus.GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported);
        var labels=campus.GetComponentsInChildren<TextMesh>();
        foreach(var exit in b.Exits)
            Assert.IsTrue(System.Array.Exists(labels,t=>t.text==exit.ExitId),exit.ExitId);
        var sim=Object.FindObjectOfType<SimulationController>();
        Assert.NotNull(sim);
        var map=new FloorRoutes(b);
        var pos=b.StartPosition;
        Assert.False(map.Clear(pos,new Vector3(23,0,10)));
        Assert.False(map.Clear(pos,new Vector3(5,0,10)));
        Assert.False(map.Clear(pos,new Vector3(-1,0,10)));
        var north=new Vector3(15,0,16);
        var south=new Vector3(15,0,4);
        Assert.True(map.Clear(pos,north));
        Assert.True(map.Clear(pos,south));
        Assert.True(map.Clear(south,new Vector3(6,0,0)));
        Assert.True(map.Clear(north,new Vector3(24,0,20)));
        Assert.IsNull(map.ExitAt(pos));
        Assert.AreEqual("EXIT-A",map.ExitAt(new Vector3(.4f,0,10)).ExitId);
        Assert.AreEqual("EXIT-C",map.ExitAt(new Vector3(6,0,.4f)).ExitId);
        Assert.AreEqual("EXIT-B",map.ExitAt(new Vector3(24,0,19.6f)).ExitId);
        var distance=FloorRoutes.Shortest(b,pos);
        Assert.That(distance,Is.InRange(12f,16f));
        var dir=Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid().ToString("N"));
        var repo=new SessionRecordRepository(dir);
        string previous=null;
        foreach(bool timeout in new[]{false,true})
        {
            pos=b.StartPosition;
            var log=new TrialLogger(()=>pos,p=>distance,3,timeout?1:60,dir);
            string id=log.BeginSession("test","ignored");
            Assert.AreNotEqual(previous,id);
            previous=id;
            sim.OnEvent+=log.Log;
            sim.Run(new ScenarioData{Id="test",TimeLimitSeconds=timeout?1:60});
            if(timeout) yield return new WaitForSeconds(1.1f);
            else
            {
                pos=north; log.SampleFrame();
                pos=new Vector3(24,0,20);
                Assert.True(sim.ReachExit("EXIT-B"));
            }
            Assert.False(sim.ReachExit("EXIT-A"));
            sim.OnEvent-=log.Log;
            var summary=sim.BuildSummary();
            log.EndSession(summary);
            var r=repo.LoadVerified(id);
            Assert.True(r.HasSidecar);
            Assert.True(new FileInfo(Path.Combine(dir,id+".json")).IsReadOnly);
            Assert.False(File.ReadAllText(Path.Combine(dir,id+".json")).Contains("ignored"));
            Assert.AreEqual(3,r.Data.scenarioRevision);
            Assert.AreEqual(timeout?"none":"EXIT-B",r.Data.exitReached);
            Assert.AreEqual(timeout?"Aborted":"Completed",r.Data.outcome);
            if(timeout)
            {
                Assert.AreEqual(1,r.Data.completionTimeSec);
                Assert.AreEqual(2,r.Data.route.Length);
                StringAssert.Contains("\"pathEfficiency\":null",File.ReadAllText(Path.Combine(dir,id+".json")));
            }
            else Assert.That(r.Data.pathEfficiency,Is.InRange(.5f,1f));
        }
    }
}
#endif
