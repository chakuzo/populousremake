using UnityEngine;
using UnityEngine.InputSystem;
using Clip = PopulousRemake.TrialMovement.Clip;

namespace PopulousRemake
{
    internal sealed partial class ShamanTrial
    {
        private static readonly Color Ivory = new Color32(255,242,211,255);
        private static readonly Color Gold = new Color32(245,194,103,255);
        private static readonly Color Bronze = new Color32(164,118,57,255);
        private static readonly Color Slate = new Color32(11,18,27,235);
        private static readonly Color Brass = new Color32(134,83,34,236);
        private static readonly Color Ink = new Color32(5,8,17,175);
        private static readonly string[] NavKeys={"1","2","3","4","5","6","7","8"};
        private float ChoiceWidth=>masks?121:155;
        private float HalfWidth=>(actors.Length+1)*ChoiceWidth*.5f;
        private static readonly string[] Shortcuts = {"WASD","Shift","Right click","Drag","Wheel","Space","P","F","?"};
        private static readonly string[] Hints = {"Walk","Run","Move","Orbit","Zoom","Cast","Pray","Hold pose","Keys"};
        private static readonly int[] Widths = {130,101,179,124,137,128,95,137,85};
        private static readonly string[] HelpLeft =
        {
            "1   2   3", "Change model", "V", "All three together", "Tab", "Next model",
            "WASD   /   Arrows", "Walk", "Right click", "Walk to a point", "Shift", "Run while moving",
            "Space", "Cast", "P", "Pray"
        };
        private static readonly string[] HelpRight =
        {
            "Drag   /   Q E", "Orbit camera", "Wheel   /   +  -", "Zoom",
            "C   /   G", "Front   /   Overhead", "F   /   .", "Freeze   /   Step", "T", "Slow motion",
            "H", "Hide interface", "R", "Reset scene", "Esc", "Exit trial"
        };
        private bool help;
        private Texture2D fade, facet;
        private GUIStyle body, title;
        private Font uiFont, labelFont;
        private float UiScale => Mathf.Min(Screen.width/1190f,Screen.height/695f);
        private float Middle => Screen.width*.5f/UiScale;
        private float Bottom => Screen.height/UiScale;

        private void SetupHud()
        {
            uiFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // TextCore returns an empty mesh for some Windows family aliases.
            // Only use the display face if the family is present.
            labelFont=System.Array.IndexOf(Font.GetOSInstalledFontNames(),"Georgia")>=0
                ? Font.CreateDynamicFontFromOSFont("Georgia",21) : uiFont;
            body=new GUIStyle {font=uiFont,alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            title=new GUIStyle {font=labelFont,alignment=TextAnchor.MiddleCenter};
            fade=new Texture2D(1,128,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp };
            for (int i=0;i<128;i++) fade.SetPixel(0,i,new Color(1,1,1,Mathf.Pow(1-i/127f,1.32f)));
            fade.Apply(false,true);
            facet=new Texture2D(64,64,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp };
            for (int i=0;i<64;i++)
            for (int j=0;j<64;j++)
                facet.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(32.6f-Mathf.Abs(i-31.5f)-Mathf.Abs(j-31.5f))));
            facet.Apply(false,true);
        }

        private void ReleaseHud()
        {
            if (fade) Destroy(fade);
            if (facet) Destroy(facet);
            if (labelFont && labelFont!=uiFont) Destroy(labelFont);
        }

        private Vector2 Logical(Vector2 pixel) => new Vector2(pixel.x,Screen.height-pixel.y)/UiScale;

        private int HudTarget(Vector2 pixel)
        {
            if (hideHud || UiScale<=0) return -1;
            var cursor=Logical(pixel);
            if (help) return 8;
            float x=cursor.x-Middle;
            if (cursor.y>14 && cursor.y<62 && Mathf.Abs(x)<HalfWidth+4)
                return Mathf.Clamp((int)((x+HalfWidth)/ChoiceWidth),0,actors.Length);
            if (cursor.y>Bottom-50 && x>=-558)
            {
                x+=558;
                for (int i=0;i<Widths.Length;i++)
                {
                    if (x<Widths[i]) return i;
                    x-=Widths[i];
                }
            }
            return -1;
        }

        private bool OverHud(Vector2 p) => HudTarget(p)>=0;
        private bool ClickHud(Vector2 screen)
        {
            int item=HudTarget(screen);
            if (item<0) return false;
            if (!help && Logical(screen).y<62)
            {
                if (item==actors.Length) ToggleGroup();
                else Select(item);
                return true;
            }
            switch (item)
            {
                case 5: Begin(Clip.Cast); break;
                case 6: Begin(Clip.Pray); break;
                case 7: frozen=!frozen; break;
                case 8: help=!help; break;
            }
            return true;
        }

        private Rect Scaled(float x,float y,float w,float h)
        {
            float s=UiScale;
            return Rect.MinMaxRect(Mathf.Round(x*s),Mathf.Round(y*s),Mathf.Round((x+w)*s),Mathf.Round((y+h)*s));
        }

        private void Band(float x,float y,float w,float h,Color color,Texture2D tex=null)
        {
            GUI.color=color;
            GUI.DrawTexture(Scaled(x,y,w,h),tex ? tex : Texture2D.whiteTexture);
        }

        private void Label(string text,float x,float y,float width,float height,int size,Color c,bool serif=false)
        {
            var style=serif ? title : body;
            style.fontSize=Mathf.Max(9,Mathf.RoundToInt(size*UiScale));
            var rect=Scaled(x,y,width,height);
            GUI.color=Color.white;
            style.normal.textColor=Ink;
            rect.y+=1;
            GUI.Label(rect,text,style);
            rect.y-=1;
            style.normal.textColor=c;
            GUI.Label(rect,text,style);
        }

        private void DrawSelection(int hover)
        {
            float start=Middle-HalfWidth,span=HalfWidth*2,w=ChoiceWidth;
            Band(start-6,14,span+12,48,Ink);
            Band(start-4,13,span+8,47,Bronze);
            Band(start-3,14,span+6,45,Slate);
            for (int i=0;i<=actors.Length;i++)
            {
                bool all=i==actors.Length;
                bool lit=grouped ? all : selected==i;
                float x=start+i*w;
                if (lit || hover==i)
                {
                    Band(x+1,16,w-2,41,lit ? Brass : new Color32(76,65,49,234),fade);
                    Band(x+2,56,w-4,2,lit ? Gold : Bronze);
                }
                if (i>0) Band(x-.5f,24,1,25,Bronze);
                Band(x+8,20,32,32,lit ? Gold : Bronze,facet);
                Band(x+10,22,28,28,lit ? Brass : Slate,facet);
                Label(all?"V":NavKeys[i],x+9,20,30,31,14,lit ? Ivory : Gold);
                Label(all?(masks?"All eight":"All three"):names[i],x+39,14,w-47,44,masks?18:20,lit ? Gold : Ivory,true);
            }
            for (int sign=-1;sign<=1;sign+=2)
            {
                float mid=Middle+sign*(HalfWidth+4);
                Band(mid-9,27,18,18,Bronze,facet);
                Band(mid-6,30,12,12,Slate,facet);
                Band(mid-3,33,6,6,Gold,facet);
            }
        }

        private void DrawHints(int hover)
        {
            Band(0,Bottom-93,Middle*2,93,new Color32(5,10,20,251),fade);
            float x=Middle-558;
            for (int i=0;i<Widths.Length;i++)
            {
                var hint=i==7 && frozen ? "Resume" : Hints[i];
                var button=Shortcuts[i];
                int w=Widths[i];
                body.fontSize=Mathf.Max(9,Mathf.RoundToInt(16*UiScale));
                float keyWidth=body.CalcSize(new GUIContent(button)).x/UiScale;
                float actionWidth=body.CalcSize(new GUIContent(hint)).x/UiScale;
                float left=x+(w-keyWidth-actionWidth-7)*.5f;
                Label(button,left-3,Bottom-46,keyWidth+6,35,16,Gold);
                Label(hint,left+keyWidth+4,Bottom-46,actionWidth+6,35,16,Ivory);
                if (i>0) Band(x,Bottom-35,1,14,new Color32(229,190,114,104));
                if (i==hover && i>4) Band(x+12,Bottom-10,w-24,1,Gold);
                x+=w;
            }
            if (slow || frozen)
            {
                string status=frozen ? "Pose held    .   Step" : "T    Slow motion";
                Band(Middle-90,Bottom-89,180,33,Slate);
                Band(Middle-90,Bottom-89,180,1,Bronze);
                Label(status,Middle-90,Bottom-89,180,32,16,Gold);
            }
        }

        private void DrawHelp()
        {
            float x=Middle-385, y=Bottom*.5f-220;
            Band(0,0,Middle*2,Bottom,new Color32(5,8,17,130));
            Band(x-2,y-2,774,444,Bronze);
            Band(x,y,770,440,Slate);
            Label("Shaman controls",x,y+8,770,62,30,Gold,true);
            Band(x+55,y+70,660,1,Bronze);
            Band(Middle,y+88,1,261,Bronze);
            for (int i=0;i<8;i++)
            for (int col=0;col<2;col++)
            {
                var hints=col==0 ? HelpLeft : HelpRight;
                float row=y+78+35*i;
                float left=x+18+col*376;
                Label(masks && col==0 && i==0 ? "1   to   8" : hints[i*2],left,row,151,35,17,Gold);
                Label(masks && col==0 && i==1 ? "All eight together" : hints[i*2+1],left+146,row,202,35,17,Ivory);
            }
            Band(x+55,y+368,660,1,Bronze);
            Label("Click to close",x,y+374,770,53,19,Gold,true);
        }

        private void OnGUI()
        {
            if (!initialized || hideHud || UiScale<=0 || Event.current.type!=EventType.Repaint) return;
            var old=GUI.color;
            var mouse=Mouse.current;
            var p=mouse!=null ? mouse.position.ReadValue() : Vector2.one*-1;
            bool top=Logical(p).y<62;
            int hover=HudTarget(p);
            DrawSelection(top ? hover : -1);
            DrawHints(top ? -1 : hover);
            if (help) DrawHelp();
            GUI.color=old;
        }
    }
}
