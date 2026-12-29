using UnityEngine;
using UnityEngine.XR;
using EvacAI.DataLogging;

namespace EvacAI.SummaryUI
{
    public sealed partial class TrialView
    {
        enum ScreenPage { Home, Help, Pin, Drills, Saved, Edit, Records, Ready }
        ScreenPage screen;
        GameObject marker;
        bool buttonDown,stickDown,backDown,setup,draw=true;
        int index,digit,scenarioIndex,recordIndex;
        string firstPin="";
        Core.Scenario preview;
        static readonly string[] Templates={"Open practice","North exit","South exit"};
        static readonly string[] Descriptions={"Any exit  /  120 s","Find B  /  90 s","Find C  /  60 s"};

        void Go(ScreenPage target,string status="")
        {
            screen=target;
            index=0;
            message=status;
            draw=true;
        }

        void HeadsetMenu(InputDevice hand,bool press)
        {
            hand.TryGetFeatureValue(CommonUsages.primaryButton,out bool a);
            hand.TryGetFeatureValue(CommonUsages.secondaryButton,out bool b);
            hand.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis);
            bool choose=a&&!buttonDown,back=b&&!backDown;
            buttonDown=a;
            backDown=b;
            bool tilt=axis.sqrMagnitude>.5f;
            int step=tilt&&!stickDown?(Mathf.Abs(axis.x)>Mathf.Abs(axis.y)?
                (int)Mathf.Sign(axis.x):-(int)Mathf.Sign(axis.y)):0;
            if(Mathf.Abs(axis.y)>Mathf.Abs(axis.x))
            {
                if(screen==ScreenPage.Drills) step*=3;
                if(screen==ScreenPage.Edit) step*=4;
                if(screen==ScreenPage.Pin) step*=5;
            }
            if(!tilt && axis.sqrMagnitude<.18f) stickDown=false;
            if(tilt) stickDown=true;
            if(draw) DrawMenu();
            if(back)
            {
                if(screen==ScreenPage.Pin && pin.Length>0) {pin=pin.Substring(0,pin.Length-1);draw=true;}
                else if(screen==ScreenPage.Drills || screen==ScreenPage.Ready) HandOver();
                else if(api.IsResearcherAuthenticated) Go(ScreenPage.Drills);
                else {pin=firstPin="";Go(ScreenPage.Home);}
            }
            else if(choose && screen==ScreenPage.Home) OpenPin();
            else if(screen==ScreenPage.Pin)
            {
                if(step!=0) {digit=(digit+step+10)%10;draw=true;}
                if(press && pin.Length<12) {pin+=digit.ToString();draw=true;}
                if(choose) SubmitPin();
            }
            else
            {
                if(step!=0 && hud.Count>0)
                {
                    index=(index+step+hud.Count)%hud.Count;
                    hud.Focus(index);
                }
                if(press||choose) ActivateCard();
            }
            if(running) {hud.Run(selected);hud.Tick(0,selected.timeLimitSec);}
            else if(draw) DrawMenu();
        }

        void OpenPin()
        {
            setup=api.NeedsDevicePin;
            firstPin=pin="";
            digit=0;
            Go(ScreenPage.Pin);
        }

        void SubmitPin()
        {
            draw=true;
            if(setup)
            {
                if(pin.Length<6) message="Use 6 to 12 digits.";
                else if(firstPin=="") {firstPin=pin;message="Repeat the same PIN.";}
                else
                {
                    if(firstPin!=pin) message="Mismatch. Start again.";
                    else
                    {
                        try {api.SetupDevicePin(pin);setup=false;message="Saved. Enter PIN to sign in.";}
                        catch(System.Exception) {setup=api.NeedsDevicePin;message="Setup failed. Try again.";}
                    }
                    firstPin="";
                }
            }
            else
            {
                var result=api.Login(pin);
                if(result.IsSuccess) Go(ScreenPage.Drills);
                else message=result.Message;
            }
            digit=0;
            pin="";
        }

        void HandOver()
        {
            api.Logout();
            savedIds=null;
            page=null;
            preview=null;
            cursor=null;
            firstPin=pin="";
            Go(ScreenPage.Home);
        }

        void DrawMenu()
        {
            draw=false;
            const string hint="Right stick: browse    /    Trigger: confirm    /    B: back";
            switch(screen)
            {
                case ScreenPage.Home:
                    preview=api.GetActiveScenario().Value;
                    hud.Home(preview,building.ObstacleSlots,message);
                    break;
                case ScreenPage.Help:
                    hud.Open("How to move","B   /   Return to the drill");
                    hud.Grid(new[]{"Left stick","Right stick","Right trigger","Exit A, B or C"},
                        new[]{"Step forward or back. Center between steps.","Turn left or right.",
                        "Aim at a green floor target to teleport.","Reach an exit before time runs out."},2);
                    break;
                case ScreenPage.Pin:
                    hud.Open(setup?(firstPin==""?"Set researcher PIN":"Confirm PIN"):"Researcher sign in",
                        "Stick: digit   /   Trigger: enter   /   A: submit   /   B: erase or back",message);
                    hud.Detail(pin.Length==0?"Enter PIN":new string('*',pin.Length),"Choose a digit with the right stick");
                    for(int i=0;i<10;i++) hud.Action(i.ToString(),"",176+i%5*212,473+i/5*112,190,98);
                    hud.Focus(digit);
                    return;
                case ScreenPage.Drills:
                    hud.Open("Choose a drill","Right stick: browse   /   Trigger: select   /   B: log out",message);
                    hud.Grid(new[]{Templates[0],Templates[1],Templates[2],"Saved drills","Custom drill","Records"},
                        new[]{Descriptions[0],Descriptions[1],Descriptions[2],"Preview and select","Time, cue and obstacles","Review or export"},3);
                    break;
                case ScreenPage.Saved:
                    hud.Open("Saved drills",hint,message);
                    hud.Detail(preview==null?"No saved drills":preview.scenarioId,
                        preview==null?"Create a drill first.":Describe(preview));
                    hud.Action("Previous","",220,532,338,114);
                    hud.Action("Select","",600,532,338,114);
                    hud.Action("Next","",980,532,338,114);
                    break;
                case ScreenPage.Ready:
                    hud.Open("Drill selected","B   /   Log out and hand over",message);
                    hud.Detail(HeadsetPanel.Title(id),seconds+" s   /   "+HeadsetPanel.Obstacles(obstacles.Count)+"\n"+cue);
                    hud.Action("Hand over","Log out for participant",226,526,354,170);
                    hud.Action("Edit","Change settings",600,526,354,170);
                    hud.Action("Drills","Choose another",974,526,354,170);
                    break;
                case ScreenPage.Edit:
                    hud.Open("Configure drill",hint,message);
                    string[] names={"Route cue","Time limit","New copy","North","South","West","East","Save changes"};
                    string[] notes={cue==""?"Any exit":cue,seconds+" s","Create and select","","","","","Update selected"};
                    for(int i=0;i<4;i++)
                    {
                        names[i+3]="Obstacle "+(i+1);
                        notes[i+3]=obstacles.Contains(building.ObstacleSlots[i].name)?"ON":"OFF";
                    }
                    hud.Grid(names,notes,4);
                    break;
                case ScreenPage.Records:
                    hud.Open("Session records",hint,message);
                    if(page!=null && page.Items.Count>0)
                    {
                        var item=page.Items[recordIndex];
                        hud.Detail(item.ScenarioId+"   /   "+item.Outcome,item.Timestamp+"   /   "+item.Integrity+"\n"+item.SessionId);
                    }
                    else hud.Detail("No records","Complete a drill first.");
                    string[] labels={"Next record","Next page","Export JSON","Export CSV"};
                    for(int i=0;i<4;i++) hud.Action(labels[i],"",180+i*280,530,266,138);
                    break;
            }
            hud.Focus(index);
        }

        static string Describe(Core.Scenario s) =>
            s.timeLimitSec+" s   /   "+HeadsetPanel.Obstacles(s.enabledObstacles.Length)+"\n"+
            (string.IsNullOrEmpty(s.informationCue)?"Reach any exit":s.informationCue);

        void Browse(int delta)
        {
            preview=null;
            if(savedIds==null||savedIds.Count==0) return;
            scenarioIndex=(scenarioIndex+delta+savedIds.Count)%savedIds.Count;
            var result=api.PreviewScenario(savedIds[scenarioIndex]);
            preview=result.Value;
            message=result.IsSuccess?(scenarioIndex+1)+" / "+savedIds.Count:result.Message;
        }

        void SelectDrill(string key)
        {
            var result=api.SelectScenario(key);
            if(!result.IsSuccess) {message=result.Message;return;}
            id=key;
            seconds=result.Value.timeLimitSec.ToString();
            cue=result.Value.informationCue;
            obstacles.Clear();
            obstacles.AddRange(result.Value.enabledObstacles);
            Go(ScreenPage.Ready);
        }

        void CreateDrill(string key)
        {
            var result=api.CreateScenario(new Core.Scenario{scenarioId=key,timeLimitSec=int.Parse(seconds),
                enabledObstacles=obstacles.ToArray(),informationCue=cue});
            if(result.IsSuccess) SelectDrill(key);
            else message=result.Message;
        }

        void ActivateCard()
        {
            draw=true;
            if(screen==ScreenPage.Home)
            {
                if(index==1) Go(ScreenPage.Help);
                else if(index==2||preview==null) OpenPin();
                else Begin();
                return;
            }
            if(screen==ScreenPage.Help) {Go(ScreenPage.Home);return;}
            if(!api.IsResearcherAuthenticated) {Go(ScreenPage.Home);return;}
            switch(screen)
            {
                case ScreenPage.Drills:
                    if(index<3)
                    {
                        var key="campus_"+Templates[index].ToLowerInvariant().Replace(' ','_');
                        var existing=api.GetScenarios();
                        foreach(var name in existing)
                            if(name==key) {SelectDrill(key);return;}
                        seconds=new[]{"120","90","60"}[index];
                        cue=new[]{"Reach any marked exit","Use EXIT-B on the north side","Use EXIT-C on the south side"}[index];
                        obstacles.Clear();
                        if(index==1) obstacles.Add(building.ObstacleSlots[1].name);
                        if(index==2) obstacles.Add(building.ObstacleSlots[0].name);
                        CreateDrill(key);
                    }
                    else if(index==3) {savedIds=api.GetScenarios();scenarioIndex=0;Go(ScreenPage.Saved);Browse(0);}
                    else if(index==4)
                    {
                        seconds="90";cue="";id="";obstacles.Clear();
                        Go(ScreenPage.Edit,"Choose New copy to create a drill.");
                    }
                    else {Go(ScreenPage.Records);Load(null);recordIndex=0;if(page!=null) message="";}
                    break;
                case ScreenPage.Ready:
                    if(index==0) HandOver();
                    else Go(index==1?ScreenPage.Edit:ScreenPage.Drills);
                    break;
                case ScreenPage.Saved:
                    if(index!=1) Browse(index==0?-1:1);
                    else if(preview!=null) SelectDrill(preview.scenarioId);
                    break;
                case ScreenPage.Edit:
                    if(index==0) cue=cue==""?"Use EXIT-B (north)":cue=="Use EXIT-B (north)"?
                        "Use EXIT-C (south)":cue=="Use EXIT-C (south)"?"Use EXIT-A (west)":"";
                    else if(index==1) seconds=(int.Parse(seconds)%300+30).ToString();
                    else if(index==2) CreateDrill("trial_"+System.Guid.NewGuid().ToString("N").Substring(0,8));
                    else if(index<7)
                    {
                        string slot=building.ObstacleSlots[index-3].name;
                        if(!obstacles.Remove(slot)) obstacles.Add(slot);
                    }
                    else if(string.IsNullOrEmpty(id)||id=="campus_open_practice"||id=="campus_north_exit"||id=="campus_south_exit")
                        message="Use New copy to save a custom drill.";
                    else
                    {
                        var update=api.ConfigureScenario(id,obstacles.ToArray(),cue,int.Parse(seconds));
                        if(update.IsSuccess) SelectDrill(id);
                        else message=update.Message;
                    }
                    break;
                case ScreenPage.Records:
                    if(index==1) {Load(cursor);recordIndex=0;if(page!=null) message="";}
                    else if(page!=null&&page.Items.Count>0)
                    {
                        if(index==0) {recordIndex=(recordIndex+1)%page.Items.Count;message="";}
                        else
                        {
                            var export=api.ExportSessionData(index==2?ExportFormat.Json:ExportFormat.Csv,
                                new[]{page.Items[recordIndex].SessionId});
                            message=export.IsSuccess?"Exported "+export.Value.ExportId:export.Message;
                        }
                    }
                    break;
            }
        }
    }
}
