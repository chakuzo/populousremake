using System.Collections.Generic;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    // Prepare one cursor per size, command and style. Both live input and
    // the simulated pointer used by captures have the same hot spot.
    internal sealed partial class IslandPointer
    {
        internal static readonly string[] Designs={"Coin","Quill","Crystal","Flame","Icon only"};
        private const int IconOnly=4,Rows=24;
        private static Texture2D sheet;
        private static int design=-1;
        private const int Cell=128;
        private const string DesignKey="Suncrest.Pointer.v1";
        private readonly Dictionary<int,Texture2D> icons=new();
        private int sunSize;
        private bool drawingIcon;

        private void RestoreHardwarePointer()
        {
            if(!drawingIcon)return;
            drawingIcon=false;
            Cursor.visible=true;
        }
        internal static int Design
        {
            get
            {
                if(design<0)design=Mathf.Clamp(PlayerPrefs.GetInt(DesignKey,IconOnly),0,Designs.Length-1);
                return design;
            }
        }
        internal static void SetDesign(int choice)
        {
            design=Mathf.Clamp(choice,0,Designs.Length-1);
            PlayerPrefs.SetInt(DesignKey,design);
            PlayerPrefs.Save();
        }

        private static Texture2D Source => sheet ? sheet : sheet=Resources.Load<Texture2D>("CoastPointers");
        internal static void Preview(Rect where,int choice)
        {
            if(!Painting)return;
            int tile=choice*32+12;
            GUI.DrawTextureWithTexCoords(where,Source,new Rect((tile%8)*.125f,(Rows-1-tile/8)/(float)Rows,.125f,1f/Rows));
        }
        private void ClearSunCursors()
        {
            Release();
            foreach(var cursor in icons.Values) Object.Destroy(cursor);
            icons.Clear();
        }

        private static int Symbol(PointerState state,IslandSpell spell) => state switch
        {
            PointerState.Move=>0,
            PointerState.Guard=>32,
            PointerState.Mask=>33,
            PointerState.Ignite=>34,
            PointerState.Preach=>35,
            PointerState.MoveBlocked=>2,
            PointerState.Build=>3,
            PointerState.Enter=>4,
            PointerState.PickUpWood=>1,
            PointerState.GatherWood=>5,
            PointerState.Worship=>6,
            PointerState.Attack=>7,
            PointerState.Query=>8,
            PointerState.BuildPlan=>9,
            PointerState.BuildPlanBlocked=>10,
            PointerState.GrabTerrain=>11,
            PointerState.Spell or PointerState.SpellBlocked or PointerState.SpellOutOfRange
                when (int)spell>=2 && (int)spell<=21=>10+(int)spell,
            PointerState.SpellBlocked=>2,
            _=>0
        };

        private void DrawSunCursor(Vector2 p,PointerState state,bool capture,IslandSpell spell,int buildingModel,int commandCount)
        {
            int size=Mathf.Clamp(Mathf.RoundToInt(Screen.height*.048f),40,82);
            if(sunSize!=size)
            {
                ClearSunCursors();
                sunSize=size;
            }
            int symbol=Symbol(state,spell);
            int badge=symbol<12?0:state==PointerState.SpellBlocked?2:state==PointerState.SpellOutOfRange?1:0;
            int tile=symbol>=32 ? 168+4*Design+symbol-32 : 32*Design+symbol;
            if(Design==IconOnly && state is PointerState.BuildPlan or PointerState.BuildPlanBlocked)
            {
                // Same shapes and order as the nine plan buttons. A blocked
                // plot keeps its building silhouette and changes to red.
                int slot=IslandHud.PlanSlot(buildingModel);
                tile=slot>0 ? 32*Designs.Length+slot-1 : 32*IconOnly+9;
                badge=state==PointerState.BuildPlanBlocked?2:0;
            }
            int key=tile+badge*Rows*8;
            float corner=symbol==0?.76f:Design switch {3=>.47f,1=>.52f,_=>.55f};
            bool centred=symbol==11 || Design==IconOnly && symbol!=0;
            var spot=Vector2.one*(centred?size/2:Mathf.Round(size*corner*5/64));
            if(!icons.TryGetValue(key,out var image))icons.Add(key,image=MakePointer(tile,size,badge));
            // Windows can shrink a 69px texture to a 32px OS pointer.
            // Draw the icon in the same screen coordinates we hit-test.
            // Only hide the OS cursor while this window owns input.
            bool icon=Design==IconOnly && symbol!=0;
            if(!capture)
            {
                if(icon)
                {
                    if(Cursor.visible)Cursor.visible=false;
                    drawingIcon=true;
                    activeCursor=image;
                }
                else if(image!=activeCursor)
                {
                    Cursor.SetCursor(image,spot,CursorMode.Auto);
                    RestoreHardwarePointer();
                    activeCursor=image;
                }
            }
            if(commandCount>1 && symbol!=11) DrawSelectionCount(p,size,centred,commandCount);
            if(capture || icon)GUI.DrawTexture(new Rect(p-spot,new Vector2(size,size)),image);
        }

        private GUIStyle counter;
        private int lastCount;
        private string digits;

        private void DrawSelectionCount(Vector2 tip,int size,bool centred,int count)
        {
            int height=Mathf.RoundToInt(Mathf.Clamp(Screen.height*.025f,20,41));
            int width=Mathf.CeilToInt(height*(count<10?1:count<100?1.27f:1.73f));
            float dx=centred?.39f*size:.52f*size;
            float x=tip.x+dx,y=tip.y+(centred?.26f:.46f)*size;
            if(x+width>Screen.width-2)x=tip.x-dx-width;
            if(y+height>Screen.height-2)y=tip.y-height-size*.34f;
            var box=new Rect(Mathf.Round(x),Mathf.Round(y),width,height);
            CoastArt.Seal(box,50,Color.white);
            counter??=new GUIStyle(GUI.skin.label)
            {
                alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,
                padding=new RectOffset(),clipping=TextClipping.Overflow
            };
            if(count!=lastCount) {lastCount=count;digits=count.ToString();}
            counter.fontSize=Mathf.RoundToInt(height*.716f);
            counter.normal.textColor=Color.black;
            box.y+=1;
            GUI.Label(box,digits,counter);
            counter.normal.textColor=Tone(0xffefb6);
            box.y-=1;
            GUI.Label(box,digits,counter);
        }

        // Area average in premultiplied colour, so a light edge on a transparent
        // texel does not leave a fringe. Resample the active tile only.
        private static Texture2D MakePointer(int tile,int size,int badge)
        {
            var tex=Source;
            var src=tex.GetPixelData<Color32>(0);
            var pixels=new Color32[size*size];
            int start=(tile%8)*Cell+(Rows-1-tile/8)*Cell*tex.width;
            const int aa=3;
            float step=(float)Cell/(size*aa);
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                int r=0,g=0,b=0,a=0;
                for(int j=0;j<aa;j++)
                for(int k=0;k<aa;k++)
                {
                    int u=(int)((aa*x+k+.5f)*step),v=(int)((aa*y+j+.5f)*step);
                    var c=src[start+u+v*tex.width];
                    if(badge!=0 && tile>=32*IconOnly)
                    {
                        // Keep a single symbol. An unavailable action goes red,
                        // a target that needs a walk turns ivory.
                        if(c.r+c.g+c.b>180)
                            c=badge==2?new Color32(255,100,70,c.a):new Color32(255,230,168,c.a);
                    }
                    else if(badge!=0 && u>81 && v>81)
                    {
                        float dx=u-104,dy=v-104;
                        float d=dx*dx+dy*dy;
                        if(d<412)
                        {
                            c=new Color32(40,23,14,255);
                            if(badge==2 && (d>180 && d<288 || d<204 && Mathf.Abs(dx-dy)<3.5f))
                                c=new Color32(255,100,70,255);
                            else if(badge==1 && Mathf.Abs(dy-Mathf.Abs(dx)+5)<4 && Mathf.Abs(dx)<12)
                                c=new Color32(255,215,118,255);
                        }
                    }
                    r+=c.r*c.a;g+=c.g*c.a;b+=c.b*c.a;a+=c.a;
                }
                if(a>0)pixels[y*size+x]=new Color32((byte)(r/a),(byte)(g/a),(byte)(b/a),(byte)(a/(aa*aa)));
            }
            var result=new Texture2D(size,size,TextureFormat.RGBA32,false)
                {name="Cursor "+tile,wrapMode=TextureWrapMode.Clamp};
            result.SetPixels32(pixels);
            result.Apply(false,false);
            return result;
        }
    }
}
