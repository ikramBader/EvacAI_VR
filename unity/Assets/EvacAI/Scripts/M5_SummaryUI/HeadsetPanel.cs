using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using EvacAI.Core;

namespace EvacAI.SummaryUI
{
    // World-space canvas. Controller focus is driven by TrialView, without a second EventSystem.
    internal sealed class HeadsetPanel : MonoBehaviour
    {
        readonly List<Button> buttons = new List<Button>();
        readonly Color navy = new Color32(9,22,40,250), tile = new Color32(28,51,76,255),
            teal = new Color32(68,238,197,255), light = new Color32(189,217,238,255),
            orange = new Color32(255,181,83,255), white = Color.white;
        Material overlay;
        Font font;
        RectTransform page;
        Image progress;
        Text timer;
        int lastSecond;
        internal static string Obstacles(int n) => n+(n==1?" obstacle":" obstacles");
        internal static string Title(string id)
        {
            switch(id)
            {
                case "campus_open_practice": return "Open practice";
                case "campus_north_exit": return "North exit";
                case "campus_south_exit": return "South exit";
                default: return id.Replace('_',' ');
            }
        }
        public int Count => buttons.Count;

        internal void Initialize()
        {
            overlay = new Material(Resources.Load<Shader>("HeadsetOverlay"));
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("Quest canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform,false);
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=Camera.main;
            canvas.sortingOrder=120;
            canvas.transform.localScale=Vector3.one*.00135f;
            ((RectTransform)canvas.transform).sizeDelta=new Vector2(1200,840);
            Hide();
        }

        internal void Hide() => gameObject.SetActive(false);

        RectTransform Rect(string title,float x,float y,float w,float h)
        {
            var rect=new GameObject(title,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(page,false);
            rect.sizeDelta=new Vector2(w,h);
            rect.anchoredPosition=new Vector2(x-600,420-y);
            return rect;
        }

        Image Box(string title,float x,float y,float w,float h,Color color)
        {
            var image=Rect(title,x,y,w,h).gameObject.AddComponent<Image>();
            image.color=color;
            image.material=overlay;
            image.raycastTarget=false;
            return image;
        }

        Text Caption(string value,float x,float y,float width,float height,int size,Color color,bool bold=false)
        {
            var t=Rect("Caption",x,y,width,height).gameObject.AddComponent<Text>();
            t.font=font;
            t.material=overlay;
            t.supportRichText=false;
            t.text=value;
            t.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment=TextAnchor.MiddleCenter;
            t.fontSize=size;
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=18;
            t.resizeTextMaxSize=size;
            t.color=color;
            t.raycastTarget=false;
            return t;
        }

        void ResetPage(string name,float y)
        {
            if(page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            buttons.Clear();
            gameObject.SetActive(true);
            transform.localPosition=new Vector3(0,y,1.6f);
            page=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(transform.GetChild(0),false);
            page.sizeDelta=new Vector2(1200,840);
        }

        internal void Open(string title,string hint,string status="")
        {
            ResetPage(title,0);
            Box("Panel",600,420,1200,840,navy);
            Box("Accent",600,6,1200,12,teal);
            Caption("EVACAI   /   CAMPUS   "+(Application.isEditor?"PREVIEW":Application.version),600,53,1100,52,32,teal,true);
            Caption(title,600,124,1140,78,58,white,true);
            Caption(status,600,692,1130,78,34,orange);
            Box("Footer",600,783,1200,104,tile);
            Caption(hint,600,783,1160,92,34,white);
        }

        internal void Action(string name,string detail,float x,float y,float w,float h)
        {
            var card=Box(name,x,y,w,h,tile);
            var button=card.gameObject.AddComponent<Button>();
            button.transition=Selectable.Transition.None;
            button.targetGraphic=card;
            buttons.Add(button);
            var title=Caption(name,x,y-(detail==""?0:h*.18f),w-24,h*.55f,40,white,true);
            title.transform.SetParent(card.transform,true);
            if(detail!="")
            {
                var note=Caption(detail,x,y+h*.20f,w-26,h*.42f,31,light);
                note.transform.SetParent(card.transform,true);
            }
        }

        internal void Focus(int index)
        {
            for(int i=0;i<buttons.Count;i++)
            {
                var button=buttons[i];
                button.image.color=i==index?teal:tile;
                foreach(var t in button.GetComponentsInChildren<Text>()) t.color=i==index?navy:white;
            }
        }

        internal void Grid(string[] names,string[] notes,int columns)
        {
            int rows=(names.Length+columns-1)/columns;
            float width=1120f/columns,height=470f/rows;
            for(int i=0;i<names.Length;i++)
                Action(names[i],notes==null?"":notes[i],40+(i%columns+.5f)*width,
                    173+(i/columns+.5f)*height,width-16,height-16);
        }

        internal void Detail(string title,string info)
        {
            Box("Preview",600,290,1110,214,tile);
            Caption(title,600,241,1080,76,42,teal,true);
            Caption(info,600,331,1060,111,34,white);
        }

        internal void Map(string[] blocked, IReadOnlyList<Transform> slots)
        {
            Box("Floor plan",310,347,512,316,tile);
            Box("Start room",310,347,148,93,navy);
            foreach(int side in new[]{-1,1})
            {
                Box("Wall",310+side*75,347,5,98,light);
                foreach(int end in new[]{-1,1}) Box("Wall",310+side*43,347+end*48,64,5,light);
            }
            Caption("YOU",310,347,137,67,35,teal,true);
            Caption("A",86,347,60,62,42,white,true);
            Caption("B",448,219,65,62,42,white,true);
            Caption("C",172,475,65,62,42,white,true);
            foreach(var slot in slots)
                if(slot && blocked!=null && System.Array.IndexOf(blocked,slot.name)>=0)
                    Box("Obstacle",310+(slot.position.x-15)*15,347-(slot.position.z-10)*13,26,26,orange);
            Caption("A  West     B  North     C  South",310,528,540,45,31,light);
            if(blocked!=null && blocked.Length>0)
            {
                Box("Key",428,465,18,18,orange);
                Caption("Obstacle",502,465,122,44,27,orange);
            }
        }

        internal void Home(Core.Scenario active,IReadOnlyList<Transform> slots,string status)
        {
            Open("Evacuation drill","Right stick: select    /    Trigger: confirm    /    A: researcher",status);
            Map(active?.enabledObstacles,slots);
            Caption(active==null?"No drill selected":Title(active.scenarioId),870,230,550,95,42,teal,true);
            Caption(active==null?"Ask the researcher to choose a drill.":
                (string.IsNullOrEmpty(active.informationCue)?"Reach any marked exit.":active.informationCue),
                870,357,550,156,39,white);
            Caption(active==null?"":active.timeLimitSec+" s   /   "+Obstacles(active.enabledObstacles?.Length??0),
                870,473,540,63,35,orange);
            Action(active==null?"Select drill (PIN)":"Start drill","",228,614,360,88);
            Action("Controls","",600,614,345,88);
            Action("Researcher","",975,614,350,88);
        }

        internal int Results(SessionSummary result, int page)
        {
            Open("YOUR RESULTS",result.Saved?"Session saved   /   B clears this screen":"Save failed   /   B clears this screen");
            Box("Outcome",600,221,1100,91,tile);
            Caption(result.Outcome+"    /    "+result.ExitReached,600,221,1050,80,48,teal,true);
            string[] titles={"TIME","DISTANCE","EFFICIENCY"};
            string[] values={result.DurationSeconds.ToString("F2")+" s",result.Distance.ToString("F2")+" m",
                result.Efficiency<0?"N/A":result.Efficiency.ToString("P1")};
            for(int i=0;i<3;i++)
            {
                float x=230+i*370;
                Box(titles[i],x,392,350,202,tile);
                Caption(titles[i],x,349,330,69,32,light,true);
                Caption(values[i],x,429,325,88,54,white,true);
            }
            Box("Efficiency track",600,530,1080,20,tile);
            float fill=1080*Mathf.Clamp01(result.Efficiency);
            if(fill>0) Box("Efficiency",60+fill/2,530,fill,20,teal);
            string line=TrialSummaryText.RoutePage(result.Route,page,out int count);
            Caption(line,600,601,1110,84,35,white);
            Action(count>1?"A   Next route page      /      B   Finish":"B     Finish","",600,683,1000,72);
            Focus(0);
            return count;
        }

        internal void Run(Core.Scenario drill)
        {
            ResetPage("Running",.45f);
            Box("Banner",600,420,1010,174,navy);
            Caption(string.IsNullOrEmpty(drill.informationCue)?"Reach a marked exit":drill.informationCue,
                719,412,720,137,38,white,true);
            timer=Caption("",221,410,235,120,46,orange,true);
            progress=Box("Time remaining",600,496,1010,12,teal);
            lastSecond=-1;
        }

        internal void Tick(float elapsed,int limit)
        {
            int left=Mathf.Max(0,Mathf.CeilToInt(limit-elapsed));
            if(left==lastSecond) return;
            lastSecond=left;
            timer.text=(elapsed<4?"ALARM\n":"")+left+" s";
            float fraction=Mathf.Clamp01((float)left/limit);
            progress.rectTransform.localScale=new Vector3(fraction,1,1);
            progress.rectTransform.anchoredPosition=new Vector2(-505*(1-fraction),-76);
            progress.color=left<=10?orange:teal;
        }

        void OnDestroy() { if(overlay) Destroy(overlay); }
    }
}
