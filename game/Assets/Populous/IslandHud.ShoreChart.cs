using System.Threading.Tasks;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private const int ChartSize=512;
        private Texture2D coastChart;
        private Task<(int seed,ShoreMap map,Color32[] pixels)> chartWork;
        private int chartSeed,seedBeforeEdit;
        private ShoreMap shownMap;
        private string seedEntry;
        private bool seedFocus;
        private bool UnappliedSeed=>Room.IsHost && seedEntry!=null &&
            (!int.TryParse(seedEntry,out int entered) || entered!=Room.Lobby.Seed);
        private void DrawRoomMap(float x,float y)
        {
            var draft=Room.Lobby;
            var choice=draft.Map;
            bool host=Room.IsHost && !draft.Restoring;
            RoomHeading(new Rect(x+24,y+92,151,22),"LANDSCAPE");
            RoomHeading(new Rect(x+197,y+92,141,22),"SIZE");
            RoomHeading(new Rect(x+360,y+92,87,22),"CAMPS");
            ShoreSelector(new Rect(x+20,y+117,164,36),choice.Name,ShoreChoice.Terrain,-1,host);
            ShoreSelector(new Rect(x+192,y+117,155,36),choice.SizeName,ShoreChoice.Size,-1,host);
            ShoreSelector(new Rect(x+355,y+117,86,36),choice.Capacity.ToString(),ShoreChoice.Capacity,-1,host);
            var origin=new Vector2(x+231.5f,y+317);
            paint.Dial(Centre(origin,324));
            if(Painting)DrawRoomTerrain(origin,draft.Seed,choice);
            Tint(Centre(origin,301),paint.Circle,Gilt);
            bool edit=draft.CanEdit(Room.Local,Room.Local);
            string caption=null;
            bool hasFreeCamp=false;
            Vector2 Mark((int x,int z) at)=>RoomMark(origin,choice,at);
            for(int i=0;i<choice.Capacity;i++)
            {
                var player=draft.Seats[i];
                var p=Mark(choice.Camp(player.Start));
                bool over=CampHighlight(i);
                if(campOver==i)
                {
                    if(MovingCamp)caption=!over?"":player.Active?"Swap starting camps":"Move here";
                    else if(player.Active)caption=ShoreRules.Colour(player.Clan)+(player.Computer?
                        "   ·   "+seating[(int)player.Player]:"   ·   "+player.Name);
                    else if(edit)caption="Take this camp";
                }
                if(player.Active)ClanMask(p,41,player.Clan,i==Room.Local,over);
                else {hasFreeCamp=true;FreeCamp(p,over);}
            }
            void Monument(int model,string name,Color glow)
            {
                var p=Mark(choice.Shrine(model));
                Tint(Centre(p,25),paint.Falloff,glow);
                Tint(Centre(p,14),paint.Gem,Obsidian);
                paint.Jewel(p,10,glow);
                if(Hot(Centre(p,30)))caption=name+"   ·   One cast";
            }
            if(choice.Totems)
            {
                Monument(EightShores.Angel,"Death Angel",Mana);
                Monument(EightShores.Volcano,"Volcano",Fire);
            }
            var option=new Rect(x+28,y+472,135,36);
            if(SunKey(option,choice.Totems?"Totems   On":"Totems   Off",choice.Totems,host,16))
                Room.SetMap(choice.With(totems:!choice.Totems));
            if(Hot(option))caption="Death Angel and Volcano";
            paint.Label(new Rect(x+169,y+473,271,35),caption??(!edit?"Starting positions":hasFreeCamp?"Drag a mask or click a free camp.":"Drag masks to swap camps."),
                15,caption!=null?Shine:Silver,TextAnchor.MiddleCenter,false,true,true);
            RoomHeading(new Rect(x+40,y+516,174,26),"MAP SEED");
            RoomHeading(new Rect(x+251,y+516,168,26),"GAME SPEED");
            if(Room.IsHost && !draft.Restoring)
            {
                if(seedEntry==null || seedBeforeEdit!=draft.Seed)
                {
                    seedBeforeEdit=draft.Seed;
                    seedEntry=draft.Seed.ToString("000000");
                }
                bool enter=GUI.enabled && Event.current.type==EventType.KeyDown &&
                    Event.current.keyCode is KeyCode.Return or KeyCode.KeypadEnter &&
                    GUI.GetNameOfFocusedControl()=="shore-seed";
                if(enter)Event.current.Use();
                seedEntry=EditSunField(new Rect(x+34,y+545,99,38),"shore-seed",seedEntry,6,ref seedFocus);
                bool editSeed=UnappliedSeed;
                bool valid=int.TryParse(seedEntry,out int value) && value is >=1 and <=999999;
                if(SunKey(new Rect(x+139,y+545,92,38),editSeed?"Apply":"Random",false,valid,16) ||
                    enter && valid && editSeed)
                {
                    Room.SetSeed(editSeed?value:1+Random.Range(0,999999));
                    GUI.FocusControl(null);
                }
            }
            else paint.Label(new Rect(x+40,y+545,150,38),draft.Seed.ToString("000000"),19,White,TextAnchor.MiddleLeft);
            ShoreSelector(new Rect(x+242,y+545,178,38),ShoreLobby.SpeedName(draft.Speed),ShoreChoice.Rate,-1,host);
        }

        // Allow only one job per lobby. When a host scrolls through
        // several maps, skip obsolete results and bake the last choice.
        private void DrawRoomTerrain(Vector2 origin,int seed,ShoreMap design)
        {
            if(chartWork!=null && chartWork.IsCompleted)
            {
                var finished=chartWork;
                chartWork=null;
                var ready=finished.GetAwaiter().GetResult();
                if(ready.seed==seed && ready.map.Equals(design))
                {
                    if(!coastChart)coastChart=new Texture2D(ChartSize,ChartSize,TextureFormat.RGBA32,true)
                    {
                        wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,name="Skirmish map"
                    };
                    coastChart.SetPixels32(ready.pixels);
                    coastChart.Apply(true,false);
                    chartSeed=seed;
                    shownMap=design;
                }
            }
            if(coastChart && chartSeed==seed && shownMap.Equals(design))
            {
                Tint(Centre(origin,296),coastChart,Color.white);
                return;
            }

            chartWork??=Task.Run(()=>(seed,design,PaintRelief(seed,design)));
            // Keep the seats usable. Never show new markers on old land.
            Tint(Centre(origin,296),paint.Disk,Tone(0x0a2540));
            for(int i=0;i<10;i++)
            {
                float a=Time.realtimeSinceStartup*4.6f-i*.54f;
                var dot=origin+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*12;
                Tint(Centre(dot,5),paint.Gem,Fade(Gilt,1-i*.09f));
            }
        }

        // Only numbers and value types cross the thread boundary. The
        // worker owns its height field and never creates a Unity texture.
        private static Color32[] PaintRelief(int seed,ShoreMap design)
        {
            var plan=new EightShores(seed,design);
            const int size=ChartSize;
            var pixels=new Color32[size*size];
            // All five samples for a pixel have the same fractional
            // coordinates. Wrap the two-cell margin once per relief.
            int n=plan.Size,stride=n+5;
            var heights=new ushort[stride*stride];
            for(int z=0;z<stride;z++)
            {
                int row=GridRoutes.Wrap(z-2,n)*n;
                for(int x=0;x<stride;x++)
                    heights[z*stride+x]=plan.Heights[row+GridRoutes.Wrap(x-2,n)];
            }
            float Sample(int p,float a,float b)
            {
                float top=heights[p]+(heights[p+1]-heights[p])*a;
                p+=stride;
                float bottom=heights[p]+(heights[p+1]-heights[p])*a;
                return top+(bottom-top)*b;
            }
            Color Ink(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
            var chalk=Ink(0xfff5dd);
            var summit=Ink(0xc7ba9e);
            var ocean=Ink(0x0a2540);
            var reef=Ink(0x2b99a5);
            var sand=Ink(0xe4ce94);
            var grass=Ink(0x76904f);
            var rock=Ink(0x928879);
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=(x+.5f)*plan.Size/size,v=(y+.5f)*plan.Size/size;
                float dx=u-design.Centre,dz=v-design.Centre;
                float r=Mathf.Sqrt(dx*dx+dz*dz);
                if(r>design.Centre)continue;
                int i=(int)u,j=(int)v,k=(j+2)*stride+i+2;
                float a=u-i,b=v-j;
                float height=Sample(k,a,b);

                uint hash=unchecked((uint)(y*size+x)*0x9e3779b1u);
                hash=unchecked((hash^(hash>>16))*0x85ebca6bu);
                float grain=(hash>>16)/131072f-.25f;
                Color pigment;
                if(height<5)
                {
                    float near=Sample(k+2,a,b)+Sample(k-2,a,b)+Sample(k-2*stride,a,b)+Sample(k+2*stride,a,b);
                    pigment=Color.Lerp(ocean,reef,Mathf.Min(1,near*.018f+(.1f+grain*.16f)));
                    if(height>.48f)pigment=Color.Lerp(pigment,chalk,.49f);
                }
                else
                {
                    float east=Sample(k+1,a,b)-Sample(k-1,a,b);
                    float north=Sample(k+stride,a,b)-Sample(k-stride,a,b);
                    float light=east*.52f-north*.41f;
                    pigment=Color.Lerp(sand,grass,(height-8)/78);
                    var stone=Color.Lerp(rock,summit,(height-480)/520);
                    pigment=Color.Lerp(pigment,stone,HillSurface.StoneCover(height,east,north));
                    pigment*=Mathf.Clamp(1+light*.0029f,.56f,1.26f);
                }
                pigment*=1+grain*.19f;
                pigment.a=Mathf.Clamp01((design.Centre-r)*3);
                pixels[y*size+x]=pigment;
            }
            return pixels;
        }
    }
}
