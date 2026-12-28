using UnityEngine;

namespace EvacAI.SummaryUI
{
    // Local styles keep the desktop panel independent of Unity's shared skin.
    internal sealed class CampusPanel
    {
        internal readonly GUIStyle title, label, button, primary, tag, field;
        readonly Texture2D blue, hover, accent, bright, dark;
        static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Texture2D Fill(int color)
        {
            var t=new Texture2D(1,1) {hideFlags=HideFlags.HideAndDontSave};
            t.SetPixel(0,0,C(color)); t.Apply();
            return t;
        }
        public CampusPanel()
        {
            dark=Fill(0x142733); blue=Fill(0x284351); hover=Fill(0x365968);
            accent=Fill(0x70e4ce); bright=Fill(0x98f6e3);
            label=new GUIStyle(GUI.skin.label){fontSize=14,wordWrap=true,richText=false,
                margin=new RectOffset(0,0,5,5)};
            label.normal.textColor=C(0xe0e9ec);
            title=new GUIStyle(label){fontSize=23,fontStyle=FontStyle.Bold};
            tag=new GUIStyle(label){fontSize=12,fontStyle=FontStyle.Bold};
            tag.normal.textColor=C(0x70e4ce);
            button=new GUIStyle(GUI.skin.button){fontSize=14,fontStyle=FontStyle.Bold,
                fixedHeight=0,stretchWidth=true,wordWrap=true,richText=false,
                padding=new RectOffset(9,9,10,10),margin=new RectOffset(0,0,4,4)};
            button.normal.background=blue; button.hover.background=hover;
            button.normal.textColor=Color.white;
            primary=new GUIStyle(button);
            primary.normal.background=accent; primary.hover.background=bright;
            primary.normal.textColor=primary.hover.textColor=C(0x0e2c33);
            field=new GUIStyle(GUI.skin.textField){fontSize=15,padding=new RectOffset(8,8,8,8)};
        }
        internal void Begin(string heading,bool tall)
        {
            float width=Mathf.Min(365,Screen.width-24);
            var rect=new Rect(12,12,width,Mathf.Min(Screen.height-24,tall?900:350));
            GUI.DrawTexture(rect,dark);
            GUI.DrawTexture(new Rect(rect.x,rect.y,width,4),accent);
            GUILayout.BeginArea(new Rect(30,30,width-36,rect.height-36));
            GUILayout.Label("EVACAI     /     CAMPUS     +     LEVEL 01",tag);
            GUILayout.Label(heading,title);
            GUILayout.Space(5);
        }
        internal void ShowTrial(string cue,int seconds,bool emergency)
        {
            float width=Mathf.Min(440,Screen.width-24);
            float height=label.CalcHeight(new GUIContent(cue),width-28);
            GUI.DrawTexture(new Rect(12,12,width,73+height),dark);
            GUI.Label(new Rect(26,19,width-28,22),
                (emergency?"EMERGENCY  /  EVACUATE NOW":"EVACUATION")+"     "+seconds+" s",tag);
            GUI.Label(new Rect(26,43,width-28,height),cue,label);
            GUI.Label(new Rect(26,48+height,width-28,26),"W / S   Move      A / D   Turn      Click   Teleport",label);
        }
        internal void Dispose()
        {
            foreach(var tex in new[]{dark,blue,hover,accent,bright}) Object.Destroy(tex);
        }
    }
}
