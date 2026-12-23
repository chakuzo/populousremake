using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        // Classic draw_globe uses 0x5000 raw units, a 40-cell horizon, and a screen radius of 4/10 height.
        private static float GlobeHorizon => WorldMap.Width * (40f/128f);
        private const int GlobeResolution = 320;
        internal bool WorldView { get; private set; }
        private Vector2 globeCenter, paintedCenter;
        private WorldMap globeMap;
        private uint globeRevision;
        private Texture2D globeTexture, stars, globeRim;
        private Vector2[] globeOffsets;
        private Color32[] globePixels;
        private byte[] globeLight;
        private bool globeDragging;

        internal void ToggleWorldView()
        {
            game.StopCameraFollow();
            game.Rig.CancelPointerGestures();
            globeDragging = false;
            if (WorldView) game.Rig.Center(globeCenter.x,globeCenter.y);
            else globeCenter = game.Rig.Focus;
            WorldView = !WorldView;
            nextMap = -1;
            game.PlayGlobeSound(WorldView);
        }

        private void PanGlobe(Vector2 position)
        {
            globeCenter = new Vector2(Mathf.Repeat(position.x,game.Map.Size),Mathf.Repeat(position.y,game.Map.Size));
            nextMap = -1;
        }

        internal void ReadGlobeKeys(Keyboard keys)
        {
            if (!WorldView || keys == null) return;
            var delta = new Vector2((keys.rightArrowKey.isPressed ? 1 : 0)-
                (keys.leftArrowKey.isPressed ? 1 : 0),
                (keys.upArrowKey.isPressed ? 1 : 0)-
                (keys.downArrowKey.isPressed ? 1 : 0));
            delta=delta.normalized*(game.Rig.ScrollSpeed*.01f);
            if(Modern && !globeDragging && journey>=.99f && Mouse.current is Mouse mouse)
                delta+=game.Rig.GlobeScroll(mouse,mouse.position.ReadValue());
            if(delta!=Vector2.zero)
                PanGlobe(globeCenter+delta*
                    (Mathf.Min(.08f,Time.unscaledDeltaTime)*26*GlobeHorizon/40));
        }

        private static Vector2 GroundOffset(Vector2 sphere)
        {
            return sphere * (GlobeHorizon/(1+Mathf.Sqrt(Mathf.Max(0,1-sphere.sqrMagnitude))));
        }

        private void PrepareGlobe()
        {
            if (globeTexture) return;
            globeTexture = new Texture2D(GlobeResolution,GlobeResolution,TextureFormat.RGBA32,false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            globeOffsets = new Vector2[GlobeResolution*GlobeResolution];
            globePixels = new Color32[globeOffsets.Length];
            globeLight = new byte[globeOffsets.Length];
            for (int i=0;i<globeOffsets.Length;i++)
            {
                var disc = new Vector2(i%GlobeResolution+.5f,i/GlobeResolution+.5f)*(2f/GlobeResolution)-Vector2.one;
                globeOffsets[i] = disc.sqrMagnitude <= 1 ? GroundOffset(disc) : new Vector2(float.NaN,float.NaN);
                // Fit to software-rendered Inferno using its 64 palette fade bands.
                globeLight[i]=(byte)Mathf.Clamp(Mathf.RoundToInt(26.45f+14.84f*disc.x+14.86f*disc.y+
                    24.15f*Mathf.Sqrt(Mathf.Max(0,1-disc.sqrMagnitude))),0,63);
            }
            const int width=1024, height=768;
            var sky = new Color32[width*height];
            for (int i=0;i<sky.Length;i++) sky[i]=new Color32(0,0,0,255);
            Color32[] colours = { Color.white,new Color32(128,128,128,255),new Color32(192,192,192,255),
                new Color32(170,128,255,255),new Color32(0,0,128,255),new Color32(128,128,192,255),
                new Color32(160,160,255,255),new Color32(180,180,180,255) };
            uint seed=123456789;
            uint NextStar()
            {
                seed=unchecked(seed*9377+0x24df);
                seed=(seed>>13) | (seed<<19);
                return (seed>>7)&65535;
            }
            for (int i=0;i<1000;i++)
            {
                int x=(int)(NextStar()*width/65536), y=(int)(NextStar()*height/65536);
                sky[y*width+x]=colours[NextStar()&7];
            }
            stars=new Texture2D(width,height,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
            stars.SetPixels32(sky);
            stars.Apply(false,true);
        }

        private void PaintGlobe()
        {
            PrepareGlobe();
            bool terrainChanged = globeMap != game.Map || globeRevision != game.Map.HeightRevision;
            if (!terrainChanged && paintedCenter.Equals(globeCenter)) return;
            if (terrainChanged)
            {
                if (globeMap != game.Map)
                {
                    if (globeRim) Object.Destroy(globeRim);
                    globeRim=game.GlobeRim();
                }
                globeMap=game.Map;
                globeRevision=game.Map.HeightRevision;
            }
            for (int i=0;i<globePixels.Length;i++)
            {
                Vector2 offset=globeOffsets[i];
                if (float.IsNaN(offset.x)) continue;
                globePixels[i]=game.GlobeColour(globeCenter.x+offset.x,globeCenter.y+offset.y,globeLight[i]);
            }
            globeTexture.SetPixels32(globePixels);
            globeTexture.Apply(false);
            paintedCenter=globeCenter;
        }

        private bool GlobePoint(Rect disc,float x,float z,out Vector2 p)
        {
            Vector2 d=new Vector2(GridRoutes.Delta(globeCenter.x,x,game.Map.Size),-GridRoutes.Delta(globeCenter.y,z,game.Map.Size))/GlobeHorizon;
            p=disc.center+d*(disc.width/(1+d.sqrMagnitude));
            return d.sqrMagnitude<=1;
        }

        private void DrawWorldView(float width,float height)
        {
            float radius=Mathf.Min(height*.4f,(width-InfernoWidth)*.49f);
            var disc=new Rect((width+InfernoWidth)*.5f-radius,height*.5f-radius,radius*2,radius*2);
            var input=Event.current;
            if (!DialogOpen && input.type==EventType.MouseDown && input.mousePosition.x>=InfernoWidth)
            {
                if (QueryHit(new Rect(InfernoWidth,0,width-InfernoWidth,height),64)) return;
                var delta=(input.mousePosition-disc.center)/radius;
                if (input.button==1 && delta.sqrMagnitude<=1)
                {
                    PanGlobe(globeCenter+GroundOffset(new Vector2(delta.x,-delta.y)));
                    ToggleWorldView();
                    input.Use();
                    return;
                }
                if (input.button==2) { globeDragging=true; input.Use(); }
            }
            if (globeDragging && input.type==EventType.MouseDrag && input.button==2)
            {
                PanGlobe(globeCenter+new Vector2(-input.delta.x,input.delta.y)*GlobeHorizon/radius);
                input.Use();
            }
            if (input.rawType==EventType.MouseUp || input.rawType==EventType.MouseLeaveWindow) globeDragging=false;
            if (input.type!=EventType.Repaint) return;
            PaintGlobe();
            GUI.DrawTexture(new Rect(InfernoWidth,0,width-InfernoWidth,height),stars);
            if (globeRim)
            {
                float scale=radius/192f;
                GUI.DrawTexture(new Rect(disc.center.x-320*scale,disc.center.y-240*scale,640*scale,480*scale),globeRim);
            }
            GUI.DrawTexture(disc,globeTexture);
            foreach (var p in game.Sim.Wildmen)
                if (p.IsWild && GlobePoint(disc,p.X,p.Z,out var w)) GlobeGlyph(w,(int)UnitRole.Brave,4);
            var head=game.Sim.FirestormHead;
            if (head!=null && GlobePoint(disc,head.X,head.Z,out var h)) Fill(new Rect(h.x-2,h.y-3,4,6),Light);
            foreach (var o in game.Map.Objects)
                if (o.Type==5 && o.Model==12 && game.Sim.TickNumber>=o.AppearTurn && GlobePoint(disc,o.Position.x,o.Position.y,out var stone))
                    Fill(new Rect(stone.x-1,stone.y-2,2,4),TribeColour((Tribe)o.Owner));
            foreach (var house in game.Sim.Dwellings)
            {
                if (!GlobePoint(disc,house.X,house.Z,out var p)) continue;
                var wall=new Rect(p.x-3,p.y-3,6,6);
                Fill(wall,TribeColour(house.Tribe));
                for (int i=0;i<house.ResidentCount;i++) Fill(new Rect(wall.x+1+i%3*1.5f,wall.y+1+i/3*2,1,1),Color.white);
            }
            foreach (var boat in game.Sim.Boats)
                if (boat.Life>0 && GlobePoint(disc,boat.X,boat.Z,out var v))
                    Fill(new Rect(v.x-3,v.y-2,6,boat.IsBalloon?5:3),TribeColour(boat.Tribe));
            GlobePerson(disc,game.Sim.MyShaman);
            foreach (var p in game.Sim.MyPeople) GlobePerson(disc,p);
            foreach (var p in game.Sim.OtherPeople) GlobePerson(disc,p);
        }

        private void GlobePerson(Rect disc,SimUnit unit)
        {
            if (!unit.IsAlive || unit.IsInsideHut || unit.Boat!=null || (unit.IsInvisible && unit.Tribe!=game.Sim.Viewer) ||
                !GlobePoint(disc,unit.X,unit.Z,out var p)) return;
            GlobeGlyph(p,(int)unit.Role,(int)unit.DisplayTribe);
        }
    }

    public sealed partial class IslandSession
    {
        internal Texture2D CoastTexture => landscape.CoastTexture;
        internal Texture2D HillsTexture => landscape.HillsTexture;
        internal Texture2D GlobeRim() => landscape.LoadGlobeRim(Folder);
        internal Color32 GlobeColour(float x,float z,byte light) => landscape.GlobeColour(x,z,light);
        private AudioSource globeSound;
        private AudioClip outward,homeward;

        // A quiet sweep and two soft overtones. Keep navigation on a dry,
        // non-spatial source so a distant or fallen shaman cannot pitch,
        // filter or cut it off. No looping bed under the music.
        internal void PlayGlobeSound(bool opening)
        {
            if(!IslandHud.Modern)
            {
                var sound=Art.FightSound(opening ? "ZOOMOUT" : "ZOOMIN");
                if(sound)followers[0].GetComponent<AudioSource>().PlayOneShot(sound);
                return;
            }
            if(!globeSound)
            {
                globeSound=RegisterEffectSource(island.AddComponent<AudioSource>(),.41f);
                globeSound.spatialBlend=0;
                outward=GlobeCue(true);
                homeward=GlobeCue(false);
            }
            globeSound.PlayOneShot(opening?outward:homeward);
        }

        private static AudioClip GlobeCue(bool opening)
        {
            const int hz=32000,length=hz*54/100;
            var data=new float[length];
            float phase=0,air=0;
            var noise=new System.Random(394);
            for(int i=0;i<length;i++)
            {
                float t=i/(length-1f);
                float pulse=Mathf.Sin(Mathf.PI*t);
                float a=Mathf.SmoothStep(0,1,opening?t:1-t);
                phase+=Mathf.Lerp(176,264,a)*(2*Mathf.PI/hz);
                air=Mathf.Lerp(air,(float)noise.NextDouble()*2-1,.075f+.14f*a);
                float tone=.167f*Mathf.Sin(phase)+.076f*Mathf.Sin(phase*1.501f)+.032f*Mathf.Sin(phase*3.003f);
                data[i]=pulse*pulse*(tone+air*.226f);
            }
            var result=AudioClip.Create(opening?"Rising tide":"Returning tide",length,1,hz,false);
            result.SetData(data,0);
            return result;
        }

        private void ReleaseGlobeAudio()
        {
            if(outward)Destroy(outward);
            if(homeward)Destroy(homeward);
            outward=homeward=null;
            globeSound=null;
        }
    }
}
