using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal Vector3 ChartPosition(int index,bool enemy) =>
            (enemy?enemyViews[index]:followers[index]).transform.position;
    }

    internal sealed partial class IslandHud
    {
        private RenderTexture chartFrame;
        private Material chartPass;
        private int chartTurn=-1;
        private const int ZoomSteps=16;
        private float chartZoom=ZoomSteps;
        private Vector2? zoomPixel;
        private float ChartSpan(float step)=>36*Mathf.Pow(game.Map.Size*1.12f/36,step/ZoomSteps);
        private void ChangeChartZoom(float delta,Vector2? pixel=null)
        {
            float next=Mathf.Clamp(chartZoom+delta,0,ZoomSteps);
            if(next==chartZoom)return;
            zoomPixel=pixel;
            chartZoom=next;
        }
        private static Vector2 ChartOffset(Vector2 point,Rect r,float span)
        {
            var delta=point-r.center;
            return new Vector2(delta.x/r.width,delta.y/r.height)*span;
        }

        // A quick flick can finish between the last MouseDrag and the
        // automatic release of hotControl. Sample the final device position
        // while the original chart transform is still frozen.
        internal void ReleaseOnChart(Vector2 pointer)
        {
            if(DialogOpen || renderedMap!=game.Map || pointer.x<0 || pointer.x>=Screen.width ||
                pointer.y<0 || pointer.y>=Screen.height)return;
            Rect map=MapRect;
            PanOnMap(ChartOffset(GuiPixel(pointer,Scale),map,MapSpan));
        }

        private void Survey(Rect r,float h)
        {
            // Publish the same transform to the rendering and pointer paths.
            // The land under a drag must not slip as the camera travels.
            if(!DraggingMap)
            {
                if(Coastal)
                {
                    // One wheel step changes scale by a constant percentage. Keep
                    // the place under the pointer fixed. The buttons use the camera.
                    if(renderedMap!=game.Map)chartZoom=ZoomSteps;
                    float span=ChartSpan(chartZoom);
                    if(chartZoom==ZoomSteps)
                        mapCenter=Vector2.one*(game.Map.Size*.5f);
                    else if(Mathf.Abs(MapSpan-span)>.0001f)
                    {
                        if(zoomPixel is Vector2 point)
                        {
                            var shift=ChartOffset(point,r,MapSpan-span);
                            mapCenter+=new Vector2(shift.x,-shift.y);
                        }
                        else mapCenter=game.Rig.Focus;
                        mapCenter=new Vector2(Mathf.Repeat(mapCenter.x,game.Map.Size),Mathf.Repeat(mapCenter.y,game.Map.Size));
                    }
                    MapSpan=span;
                    zoomPixel=null;
                    radarHeading=0;
                }
                else
                {
                    float width=MapSpans[RequestedMapIndex];
                    if(renderedMap!=game.Map)MapSpan=width;
                    else if(chartTurn!=Time.frameCount)
                    {
                        MapSpan=Mathf.Lerp(MapSpan,width,1-Mathf.Exp(-22*Time.unscaledDeltaTime));
                        if(Mathf.Abs(MapSpan-width)<.02f)MapSpan=width;
                    }
                    chartTurn=Time.frameCount;
                    mapCenter=game.Rig.Focus;
                    radarHeading=game.Rig.Heading;
                }
                float a=radarHeading*Mathf.Deg2Rad;
                radarRight=new Vector2(Mathf.Cos(a),-Mathf.Sin(a));
                radarUp=new Vector2(-radarRight.y,radarRight.x);
            }

            if(!chartPass)
            {
                chartPass=new Material(Resources.Load<Shader>("SunCompass"));

                chartFrame=new RenderTexture(384,384,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                {name="Navigator",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            }
            var rig=game.Rig;
            var camera=rig.Camera;
            chartPass.SetTexture("_Hills",game.HillsTexture);
            chartPass.SetTexture("_Coast",game.CoastTexture);
            chartPass.SetVector("_Origin",new Vector4(mapCenter.x,mapCenter.y,MapSpan,1f/game.Map.Size));
            chartPass.SetVector("_Axes",new Vector4(radarRight.x,radarRight.y,radarUp.x,radarUp.y));
            chartPass.SetVector("_Basin",new Vector4(rig.Focus.x,rig.Focus.y,rig.ChartLevel,WorldLandscape.Curvature));
            chartPass.SetVector("_Frame",new Vector4(Coastal?-1:2*DeckHeight/h-1,Coastal?1:1-86/h,r.width,chartFrame.width));
            var eye=camera.transform.position;
            chartPass.SetVector("_Watch",new Vector4(eye.x,eye.y,eye.z,Coastal?RailFraction:0));
            chartPass.SetMatrix("_Survey",camera.projectionMatrix*camera.worldToCameraMatrix);
            var saved=RenderTexture.active;
            Graphics.Blit(null,chartFrame,chartPass);
            RenderTexture.active=saved;
            renderedMap=game.Map;
        }

        private Color ChartInk(Tribe tribe)=>TribeInk(game.Sim.BannerFor(tribe));

        private void MarkWild(Vector2 p,float size)
        {
            Tint(Centre(p,size+1.7f),paint.Gem,Fade(Obsidian,.9f));
            Tint(Centre(p,size),paint.Gem,Tone(0xffe3a1));
        }

        private void DrawChart(Rect r)
        {
            var sim=game.Sim;
            Vector2 cursor=HudPointer;
            bool pointing=Hot(r) && !DraggingMap && !game.CameraOwnsPointer &&
                ChartOffset(cursor,r,1).sqrMagnitude<MapRadiusSquared;
            string hint=null;
            Color light=White;
            float best=36;
            bool Near(Vector2 p,Color ink,float priority=0)
            {
                if(!pointing)return false;
                float weight=(cursor-p).sqrMagnitude-priority;
                if(weight>best)return false;
                best=weight;light=ink;return true;
            }
            void Shrine(float x,float z,string name)
            {
                if(!MapPoint(r,x,z,out var p))return;
                paint.Jewel(p,10,Shine);
                if(Near(p,Shine,7))hint=name;
            }
            if(sim.IsFourTribeMatch)
            {
                foreach(var person in sim.Wildmen)
                    if(person.IsWild && MapPoint(r,person.X,person.Z,out var spot))
                    {
                        MarkWild(spot,Mathf.Clamp(2*r.width/MapSpan,2.6f,4.5f));
                        if(Near(spot,Shine,-8))hint="Wild person";
                    }
                if(!Coastal || sim.OnShores)for(int i=0;i<sim.TribeSlots;i++)
                {
                    var tribe=(Tribe)i;
                    if(!sim.ActiveTribe(tribe))continue;
                    var home=sim.TribalOrigin(tribe);
                    if(!MapPoint(r,home.x,home.z,out var p))continue;
                    float size=Mathf.Clamp(6*r.width/MapSpan,13,28);
                    Tint(Centre(p,size+1),paint.Circle,Obsidian);
                    Tint(Centre(p,size),paint.Circle,ChartInk(tribe));
                    if(Near(p,ChartInk(tribe)))hint=tribe==game.Sim.Viewer?"Your home":TribalName(tribe)+" home";
                }
            }
            else
            {
                if(sim.Head is {} bridge)Shrine(bridge.X,bridge.Z,"Land Bridge");
                if(sim.LightningHead is {} bolt)Shrine(bolt.X,bolt.Z,"Lightning");
                if(sim.Vault is {} vault)Shrine(vault.X,vault.Z,"Vault of Knowledge");
            }
            if(sim.FirestormHead is {} fire)Shrine(fire.X,fire.Z,"Firestorm");
            if(sim.AngelHead is {Depleted:false} angel)Shrine(angel.X,angel.Z,"Death Angel totem");
            if(sim.VolcanoHead is {Depleted:false} volcano)Shrine(volcano.X,volcano.Z,"Volcano totem");
            int count=sim.IsFourTribeMatch?sim.Dwellings.Count:game.HasHutPlan?sim.TrainingHuts.Count:0;
            float breadth=Mathf.Clamp(2.1f*r.width/MapSpan,5.5f,9);
            for(int i=0;i<count;i++)
            {
                var hut=MapSite(i);
                if(!MapPoint(r,hut.X,hut.Z,out var p))continue;
                var house=sim.IsFourTribeMatch?sim.Dwellings[i]:null;
                var tribe=house?.Tribe??game.Sim.Viewer;
                Color team=ChartInk(tribe);
                float size=breadth+(house?.Model==4?1:0);
                var tile=Centre(p,size);
                Box(tile,Obsidian);
                if(hut.Complete)Box(In(tile,1.1f),team);
                else Rim(In(tile,1),team,1);
                if(Near(p,team))hint=(tribe==game.Sim.Viewer?"":TribalName(tribe)+" ")+(house!=null?SiteCaption(house):hut.Complete?"Warrior hut":"Warrior hut plan");
            }
            foreach(var boat in sim.Boats)
            {
                if(boat.Life<=0 || !MapPoint(r,boat.X,boat.Z,out var p))continue;
                var flag=ChartInk(boat.Tribe);
                var symbol=boat.IsBalloon?paint.Disk:paint.Gem;
                Tint(Centre(p,10),symbol,Obsidian);
                Tint(Centre(p,7.5f),symbol,flag);
                Tint(Centre(p,4),symbol,Obsidian);
                if(Near(p,flag))hint=boat.IsBalloon?"Balloon":"Boat";
            }

            int leaders=0;
            void Dot(SimUnit person,int index,bool enemy)
            {
                if(!person.IsAlive || person.IsInsideHut || person.Imprisoned || enemy && person.IsInvisible)return;
                bool leader=person.Role==UnitRole.Shaman;
                if(person.Boat!=null && !leader)return;
                if(leader && (person.IsGhost || (leaders & (1<<(int)person.Tribe))!=0))return;
                var at=game.ChartPosition(index,enemy);
                if(!MapPoint(r,at.x,at.z,out var p))return;
                var team=ChartInk(person.DisplayTribe);
                if(leader)leaders|=1<<(int)person.Tribe;
                MarkFollower(p,person,false,!enemy && game.IsSelected(index));
                if(Near(p,team,leader?10:2))
                    hint=enemy?RivalName(person):"Your "+person.Role;
            }
            for(int i=0;i<sim.OtherPeople.Count;i++)if(sim.OtherPeople[i].Role!=UnitRole.Shaman)Dot(sim.OtherPeople[i],i,true);
            for(int i=1;i<=sim.MyPeopleCount;i++)Dot(game.UnitAt(i),i,false);
            foreach(var creature in sim.Angels)
            {
                if(!creature.Alive || !MapPoint(r,creature.X,creature.Z,out var flight))continue;
                var flag=ChartInk(creature.Tribe);
                MarkAngel(flight,creature.Tribe,22);
                if(Near(flight,flag,13))hint=TribalName(creature.Tribe)+" Death Angel";
            }
            for(int i=0;i<sim.OtherPeople.Count;i++)if(sim.OtherPeople[i].Role==UnitRole.Shaman)Dot(sim.OtherPeople[i],i,true);
            Dot(sim.MyShaman,0,false);
            if(game.RallyMarker is {} flagPoint && MapPoint(r,flagPoint.x,flagPoint.z,out var point))DrawFlag(point,.54f);
            if(rallyAimCell is Vector2Int aim && MapPoint(r,aim.x,aim.y,out var target))
                Tint(Centre(target,14),paint.Circle,rallyAimValid?Life:Fire);
            foreach(var flash in game.Flashes)
            {
                float t=(flash.until-Time.unscaledTime)/IslandSession.AcknowledgeSeconds;
                if(t<=0 || !MapPoint(r,flash.aim.x,flash.aim.y,out var p))continue;
                var colour=FlashColour(flash.kind);
                float alpha=Mathf.Min(t*3,1);
                Tint(Centre(p,15+15*t),paint.Circle,Fade(Obsidian,alpha));
                Tint(Centre(p,13+15*t),paint.Circle,Fade(colour,alpha));
                Tint(Centre(p,17),paint.Falloff,Fade(colour,.8f*alpha));
            }

            if(!Coastal)
            {
                paint.Dial(In(r,-39));
                var north=r.center+new Vector2(radarRight.y,-radarUp.y)*85;
                Tint(Centre(north,23),paint.Gem,Gilt);
                Tint(Centre(north,20),paint.Gem,Deep);
                paint.Label(Centre(north,20),"N",12,Shine);
            }
            PaintPings(r);
            DrawMapPing(r,false);
            DrawMapPing(r,true);
            if(pointing && hint!=null)
            {
                if(Coastal){Tip(r,hint,"Click to visit    /    Right-click to order");return;}
                var tag=new Rect(12,r.y-70,209,35);
                paint.Plaque(tag,13,true);
                paint.Label(tag,hint,15,Color.Lerp(light,White,.48f));
            }
        }

        private void DrawSunCompass(float h)
        {
            var r=CompassRect(h);
            if(Painting)Survey(r,h);
            UpdateRallyAim(r);
            if(Painting)
            {
                if(!Coastal)
                {
                    Tint(In(r,-32),paint.Disk,Tone(0x010508,.66f));
                    Tint(In(r,-28),paint.Disk,Deep);
                }
                Tint(r,chartFrame,Color.white);
                DrawChart(r);
            }
            ReadMapInput(r);
            if(Coastal)
            {
                for(int i=0;i<2;i++)
                {
                    var key=Rail(i==0?3:172,105,23,23);
                    bool enabled=i==0?chartZoom<ZoomSteps:chartZoom>0;
                    Plate(key,false,!enabled);
                    Stamp(key,i==0?63:62,16*RailScale,false,enabled?1:.55f);
                    if(Click(key,enabled))ChangeChartZoom(i==0?2:-2);
                    Tip(key,i==0?"Zoom out":"Zoom in","Buttons centre on the camera. Scroll to zoom around the pointer.");
                }
                return;
            }
            if(SunKey(new Rect(20,h-40,34,32),"-",false,RequestedMapIndex<MapSpans.Length-1,18))SetMapZoom(RequestedMapIndex+1);
            if(SunKey(new Rect(179,h-40,34,32),"+",false,RequestedMapIndex>0,18))SetMapZoom(RequestedMapIndex-1);
            if(game.Sim.IsFourTribeMatch)
            {
                Rect globe=new(75,h-37,83,32);
                if(SunKey(globe,WorldView?"Return":"World",WorldView))ToggleWorldView();
                Tip(globe,"World view","Switch between the globe and your tribe.");
            }
        }
    }
}
