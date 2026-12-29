using UnityEngine;
using UnityEngine.XR;
using EvacAI.DataLogging;

namespace EvacAI.SummaryUI
{
    public sealed partial class TrialView
    {
        GameObject marker;
        bool panel, buttonDown, stickDown, backDown;
        int index, digit, scenarioIndex, recordIndex;
        string entry="", firstPin=""; bool setup;
        // Local configuration uses the same facade and lockout as the desktop panel.
        bool HeadsetMenu(InputDevice hand,bool press)
        {
            if(summary!=null) return false;
            hand.TryGetFeatureValue(CommonUsages.primaryButton,out bool a);
            hand.TryGetFeatureValue(CommonUsages.secondaryButton,out bool b);
            bool choose=a && !buttonDown, back=b && !backDown;
            buttonDown=a;
            backDown=b;
            if(!panel)
            {
                if(!choose) return false;
                panel=true; setup=api.NeedsDevicePin; firstPin=pin=""; digit=0;
                choose=false;
                message="";
            }
            hand.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis);
            bool tilt=axis.sqrMagnitude>.5f;
            int step=tilt && !stickDown ? (Mathf.Abs(axis.x)>Mathf.Abs(axis.y)?
                (int)Mathf.Sign(axis.x):-(int)Mathf.Sign(axis.y)):0;
            stickDown=tilt;
            if(!api.IsResearcherAuthenticated)
            {
                digit=(digit+step+10)%10;
                if(press && pin.Length<12) pin+=digit.ToString();
                if(back && pin.Length==0) {panel=false; firstPin=""; digit=0; return true;}
                else if(back) pin=pin.Substring(0,pin.Length-1);
                if(choose)
                {
                    if(setup)
                    {
                        if(pin.Length<6) message="Use 6 to 12 digits.";
                        else if(firstPin=="") { firstPin=pin; message="Repeat the same PIN."; }
                        else if(firstPin!=pin) { firstPin=""; message="Mismatch. Start again."; }
                        else
                        {
                            try { api.SetupDevicePin(pin); setup=false; message="Saved. Enter PIN to sign in."; }
                            catch(System.Exception) { setup=api.NeedsDevicePin; message="Setup failed. Try again."; }
                            firstPin="";
                        }
                        digit=0; pin="";
                        return true;
                    }
                    var r=api.Login(pin);
                    pin="";
                    message=r.IsSuccess?"":r.Message;
                    index=0;
                }
                hud.Show((setup?(firstPin==""?"Set device PIN   ":"Confirm PIN   "):"Researcher PIN   ")+new string('*',pin.Length)+"\nStick: "+digit+
                    "    Trigger: enter digit\nA: submit    B: erase / return\n"+Wrap(message));
                return true;
            }
            if(back)
            {
                api.Logout();
                panel=false;
                page=null;
                cursor=null;
                entry=message="";
                return true;
            }
            string[] options={"Select saved scenario","Create scenario","Change cue","Time limit",
                "Toggle obstacle 1","Toggle obstacle 2","Toggle obstacle 3","Toggle obstacle 4",
                "Save configuration","Browse records","Export JSON","Export CSV","Next records"};
            index=(index+step+options.Length)%options.Length;
            if(press || choose)
            {
                if(index==0)
                {
                    var list=api.GetScenarios();
                    if(list.Count==0) message="No scenarios";
                    else
                    {
                        id=list[scenarioIndex++%list.Count];
                        var result=api.SelectScenario(id);
                        Report(result);
                        if(result.IsSuccess)
                        {
                            var active=result.Value;
                            seconds=active.timeLimitSec.ToString();
                            cue=active.informationCue;
                            obstacles.Clear();
                            obstacles.AddRange(active.enabledObstacles);
                        }
                    }
                }
                else if(index==1)
                {
                    id="trial_"+System.Guid.NewGuid().ToString("N").Substring(0,8);
                    Report(api.CreateScenario(new Core.Scenario{scenarioId=id,timeLimitSec=int.Parse(seconds),
                        enabledObstacles=obstacles.ToArray(),informationCue=cue}));
                    if(api.SelectScenario(id).IsSuccess) message="Created and selected "+id;
                }
                else if(index==2) cue=cue==""?"Use the north exit":cue=="Use the north exit"?
                    "Use the south exit":cue=="Use the south exit"?"Use the west exit":"";
                else if(index==3) seconds=(int.Parse(seconds)%300+30).ToString();
                else if(index>=4 && index<=7)
                {
                    string slot=building.ObstacleSlots[index-4].name;
                    if(!obstacles.Remove(slot)) obstacles.Add(slot);
                }
                else if(index==8) Report(api.ConfigureScenario(id,obstacles.ToArray(),cue,int.Parse(seconds)));
                else if(index==9 || index==12)
                {
                    if(index==12 || page==null || page.Items.Count==0)
                    {
                        Load(index==12?cursor:null);
                        recordIndex=0;
                    }
                    else recordIndex=(recordIndex+1)%page.Items.Count;
                    if(page!=null && page.Items.Count>0)
                    {
                        var r=page.Items[recordIndex];
                        entry=r.SessionId+"\n"+r.ScenarioId+" "+r.Outcome+" "+r.Integrity;
                    }
                    else entry="No records";
                }
                else if(page!=null && page.Items.Count>0)
                {
                    var result=api.ExportSessionData(index==10?ExportFormat.Json:ExportFormat.Csv,
                        new[]{page.Items[recordIndex].SessionId});
                    message=result.IsSuccess?"Exported "+result.Value.ExportId:result.Message;
                }
                else message="Browse records first";
            }
            hud.Show("Researcher   |   B: hand over\nStick: browse   Trigger: apply\n> "+options[index]+"\n"+
                Wrap(id+"   "+seconds+" s\n"+cue+"\n"+string.Join(", ",obstacles)+"\n"+entry+"\n"+message));
            return true;
        }
    }
}
