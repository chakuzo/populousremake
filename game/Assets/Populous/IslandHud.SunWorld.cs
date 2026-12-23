using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private RenderTexture atlasFrame;
        private Material atlasPass;


        private Vector2 lastGlobePoint,firstGlobePoint;
        private bool rolledGlobe;

        // One continuous trip in either direction, even on a second Enter
        // partway through. Only the eye rises. The saved zoom and bearing
        // remain exactly where they were when the trip started.
        private float journey;
        internal bool ViewingWorld => WorldView || journey>0;

        internal void AdvanceGlobe()
        {
            if(!Modern || game.ArenaView)journey=0;
            else journey=Mathf.MoveTowards(journey,WorldView?1f:0f,Time.unscaledDeltaTime/.54f);
            game.Rig.LiftToAtlas(journey);
        }

        private void DrawJourney(float width,float height)
        {
            if(!Painting || journey<=0)return;
            float radius=AtlasRadius(width,height);
            float t=Mathf.SmoothStep(0,1,journey);
            float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.61f,journey));
            if(reveal<=0)return;
            float diameter=radius*2*Mathf.Pow(4.6f,1-t);
            var disc=Centre(new Vector2(width*.5f,height*.5f),diameter);
            SunPlanet(new Rect(0,0,width,height),disc,reveal);
        }

        private static float AtlasRadius(float width,float height) =>
            Mathf.Min((height-131)*.461f,(width-670)*.452f);

        private void DisposeAtlas()
        {
            if(atlasFrame) {atlasFrame.Release();Object.Destroy(atlasFrame);}
            if(atlasPass)Object.Destroy(atlasPass);

            if(chartFrame) {chartFrame.Release();Object.Destroy(chartFrame);}
            if(chartPass)Object.Destroy(chartPass);
        }

        private void SunPlanet(Rect screen,Rect globe,float opacity=1)
        {
            if(!Painting)return;

            if(!atlasPass)
            {
                atlasPass=new Material(Resources.Load<Shader>("SunAtlas"));

            }
            int n=game.Map.Size;
            float ratio=Mathf.Min(1f,2560f/Screen.width);
            int width=Mathf.RoundToInt(Screen.width*ratio),height=Mathf.RoundToInt(Screen.height*ratio);
            if(!atlasFrame || atlasFrame.width!=width || atlasFrame.height!=height)
            {
                if(atlasFrame) {atlasFrame.Release();Object.Destroy(atlasFrame);}
                atlasFrame=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                { name="World view",filterMode=FilterMode.Bilinear };
            }
            atlasPass.SetTexture("_Hills",game.HillsTexture);
            atlasPass.SetTexture("_Coast",game.CoastTexture);
            atlasPass.SetVector("_Eye",new Vector4(globeCenter.x,globeCenter.y,GlobeHorizon,1f/n));
            atlasPass.SetVector("_Stage",new Vector4(globe.center.x/screen.width,1-globe.center.y/screen.height,
                2*screen.width/globe.width,2*screen.height/globe.width));
            atlasPass.SetFloat("_Clock",Time.unscaledTime);
            var saved=RenderTexture.active;
            Graphics.Blit(null,atlasFrame,atlasPass);
            RenderTexture.active=saved;
            var savedTint=GUI.color;
            GUI.color=new Color(1,1,1,opacity);
            GUI.DrawTexture(screen,atlasFrame,ScaleMode.StretchToFill,opacity<1);
            GUI.color=savedTint;
        }

        private void ReadSunGlobe(Rect globe,float radius)
        {
            var e=Event.current;
            Vector2 p=(e.mousePosition-globe.center)/radius;
            p.y=-p.y;
            if(!GUI.enabled || e.rawType==EventType.MouseLeaveWindow)
            {
                globeDragging=false;
                return;
            }
            if(e.type==EventType.MouseDown && p.sqrMagnitude<=1)
            {
                if(e.button==1 || (e.button==0 && e.clickCount>1))
                {
                    PanGlobe(globeCenter+GroundOffset(p));
                    ToggleWorldView();
                }
                else if(e.button is 0 or 2)
                {
                    globeDragging=true;rolledGlobe=false;
                    lastGlobePoint=firstGlobePoint=p;
                }
                e.Use();
            }
            if(!globeDragging)return;
            if(e.type==EventType.MouseDrag)
            {
                rolledGlobe|=(p-firstGlobePoint).sqrMagnitude>.00016f;
                if(rolledGlobe)
                {
                    Vector2 Anchor(Vector2 q) => GroundOffset(Vector2.ClampMagnitude(q,.93f));
                    PanGlobe(globeCenter+Anchor(lastGlobePoint)-Anchor(p));
                    lastGlobePoint=p;
                }
                e.Use();
            }
            if(e.rawType==EventType.MouseUp)
            {
                if(!rolledGlobe && e.button==0 && p.sqrMagnitude<=1)PanGlobe(globeCenter+GroundOffset(p));
                globeDragging=false;
                if(e.type!=EventType.Used)e.Use();
            }
        }

        private void DrawSunWorld(float width,float height)
        {
            if(journey<1)
            {
                DrawJourney(width,height);
                return;
            }
            float radius=AtlasRadius(width,height);
            Rect globe=Centre(new Vector2(width*.5f,height*.5f),2*radius);
            ReadSunGlobe(globe,radius);
            SunPlanet(new Rect(0,0,width,height),globe);
            if(Painting)DrawGlobeTokens(globe);
            int lanes=game.Sim.Shores?.ActiveCount??4;
            float panelHeight=158+47*lanes;
            var left=new Rect(46,height*.5f-panelHeight*.5f,254,panelHeight);
            paint.Plaque(left,29,true);
            paint.Emblem(new Rect(left.center.x-42,left.y-49,84,80));
            paint.Label(new Rect(left.x,left.y+30,left.width,50),"Tribes",25,Shine,TextAnchor.MiddleCenter,true);
            SunDivider(left.center.x,left.y+87,105);
            int lane=0;
            for(int i=0;i<game.Sim.TribeSlots;i++)
            {
                var tribe=(Tribe)i;
                if(!game.Sim.ActiveTribe(tribe))continue;
                var a=new Rect(left.x+20,left.y+103+(lane++)*47,left.width-40,42);
                var ink=ChartInk(tribe);
                if(Hot(a))
                {
                    Box(a,Fade(ink,.13f));
                    Rim(a,Fade(ink,.39f));
                }
                if(game.Sim.OnShores)ClanMask(new Vector2(a.x+19,a.center.y),29,(int)game.Sim.BannerFor(tribe));
                else paint.Orb(new Vector2(a.x+21,a.center.y),16,ink);
                string player=TribalName(tribe);
                paint.Label(new Rect(a.x+38,a.y,128,42),player,paint.Measure(player,18)>128?14:18,White,TextAnchor.MiddleLeft);
                paint.Label(new Rect(a.xMax-64,a.y,53,42),game.TribePopulation(tribe).ToString(),19,ink,TextAnchor.MiddleRight);
                if(Click(a))
                {
                    PanGlobe(TribeDestination(tribe,Spectating));
                }
            }
            paint.Label(new Rect(left.x,left.yMax-51,left.width,32),Spectating?"Click to find a Shaman":"Click to locate a home",15,Silver);
            var key=new Rect(width-300,height*.5f-173,254,346);
            paint.Plaque(key,29,true);
            paint.Label(new Rect(key.x,key.y+28,key.width,42),"World view",24,Shine,TextAnchor.MiddleCenter,true);
            SunDivider(key.center.x,key.y+82,105);
            void Help(int i,string action,string gesture)
            {
                float y=key.y+91+i*59;
                paint.Label(new Rect(key.x,y,key.width,30),action,18,White);
                paint.Label(new Rect(key.x,y+27,key.width,22),gesture,15,Silver);
            }
            Help(0,"Turn the globe",game.Rig.EdgeScrolling?"Drag  /  Edges  /  Arrow keys":"Drag  /  Arrow keys");
            Help(1,"Centre a location","Left-click");
            Help(2,"Visit a location","Right-click");
            if(SunKey(new Rect(key.x+23,key.yMax-64,key.width-46,43),"Back to island   [Enter]",false,true,16))ToggleWorldView();
            paint.Frieze(new Rect(width*.5f-185,6,370,60));
            paint.Label(new Rect(width*.5f-138,9,276,57),Room!=null?Room.Rules.Map.Name:IslandTitle(game.CurrentIsland),24,White,TextAnchor.MiddleCenter,true);
            var chosen=game.MinimapCell(globeCenter);
            paint.Label(new Rect(width*.5f-160,height-54,320,34),$"Centre    {chosen.x}  /  {chosen.y}",17,Silver);
        }

        private void DrawGlobeTokens(Rect globe)
        {
            Color Team(Tribe tribe) => ChartInk(tribe);
            foreach(var person in game.Sim.Wildmen)
                if(person.IsWild && GlobePoint(globe,person.X,person.Z,out var p))
                    MarkWild(p,5.4f);
            foreach(var boat in game.Sim.Boats)
                if(boat.Life>0 && GlobePoint(globe,boat.X,boat.Z,out var p))
                {
                    Tint(Centre(p,17),paint.Gem,Obsidian);
                    Tint(Centre(p,12),paint.Gem,Team(boat.Tribe));
                }
            var head=game.Sim.FirestormHead;
            if(head!=null && GlobePoint(globe,head.X,head.Z,out var headPoint))
                paint.Jewel(headPoint,15,Shine);
            if(game.Sim.AngelHead is {Depleted:false} angel && GlobePoint(globe,angel.X,angel.Z,out var a))paint.Jewel(a,17,Mana);
            if(game.Sim.VolcanoHead is {Depleted:false} volcano && GlobePoint(globe,volcano.X,volcano.Z,out var v))paint.Jewel(v,17,Fire);
            for(int i=0;i<game.Sim.TribeSlots;i++)
            {
                if(!game.Sim.ActiveTribe((Tribe)i))continue;
                var home=game.Sim.TribalOrigin((Tribe)i);
                if(!GlobePoint(globe,home.x,home.z,out var p))continue;
                Tint(Centre(p,48),paint.Circle,Obsidian);
                Tint(Centre(p,46),paint.Circle,ChartInk((Tribe)i));
            }
            // Draw ordinary troops first, then buildings, then the real
            // shamans. A crowd cannot paint over its leader or a house.
            int leaders=0;
            bool heroPass=false;
            void Person(SimUnit person)
            {
                bool leader=person.Role==UnitRole.Shaman;
                if(leader!=heroPass || !person.IsAlive || person.Imprisoned || person.IsInsideHut ||
                   person.Boat!=null && !leader || (person.IsInvisible && person.Tribe!=game.Sim.Viewer) ||
                   !GlobePoint(globe,person.X,person.Z,out var p))return;
                if(leader)
                {
                    int flag=1<<(int)person.Tribe;
                    if(person.IsGhost || (leaders&flag)!=0)return;
                    leaders|=flag;
                }
                MarkFollower(p,person,true);
            }
            foreach(var person in game.Sim.MyPeople)Person(person);
            foreach(var person in game.Sim.OtherPeople)Person(person);
            string label=null;
            float closest=15*15;
            foreach(var house in game.Sim.Dwellings)
            {
                if(!GlobePoint(globe,house.X,house.Z,out var p))continue;
                int icon=PlanSlot(house.PlanModel);
                if(icon<0)continue;
                var team=Team(house.Tribe);
                float d=(HudPointer-p).sqrMagnitude;
                bool hot=d<closest;
                if(hot)
                {
                    closest=d;
                    label=(house.Tribe==game.Sim.Viewer?"":house.Tribe+" ")+SiteCaption(house);
                }
                float size=(hot?26:house.IsHouse?18:21);
                Tint(Centre(p,size+3),paint.Disk,Obsidian);
                Tint(Centre(p,size),paint.Disk,hot?Bone:team);
                if(!house.Complete)Tint(Centre(p,size-3),paint.Disk,Obsidian);
                CoastArt.Seal(Centre(p,size*.91f),icon+3,house.Complete?Obsidian:team);
            }
            foreach(var creature in game.Sim.Angels)
                if(creature.Alive && GlobePoint(globe,creature.X,creature.Z,out var flight))
                    MarkAngel(flight,creature.Tribe,32);
            heroPass=true;
            Person(game.Sim.MyShaman);
            foreach(var person in game.Sim.OtherPeople)Person(person);
            if(label!=null)
            {
                var b=new Rect(HudPointer.x-116,HudPointer.y<64?HudPointer.y+22:HudPointer.y-43,232,29);
                Box(b,Fade(Obsidian,.95f));
                paint.Label(b,label,16,Bone);
            }
            for(int i=0;i<4;i++)
            {
                var offset=new Vector2(i<2?i*2-1:0,i>1?i*2-5:0);
                Line(globe.center+offset*27,globe.center+offset*38,Obsidian,4);
                Line(globe.center+offset*27,globe.center+offset*38,White,2);
            }
        }
    }
}
