using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal SummonedAngel SkyHover { get; private set; }
        internal (SummonedAngel target,OrderFlash flash,float until) SkySignal;
        private bool aimingAtDragon;
        internal SkySpirit FlyingModel(SummonedAngel dragon)=>landscape?.Spirit(dragon);

        private bool PointAtDragon(Ray ray,float ground)
        {
            SkyHover=null;
            aimingAtDragon=false;
            if(!IslandHud.Modern || Sim.Angels.Count==0 || ray.direction==Vector3.zero ||
                PlacingHut || ChoosingRallyPoint || AimingAdvance || QuickAdvance || Targeting && !TargetingLightning)
                return false;
            float best=ground;
            foreach(var dragon in Sim.Angels)
            {
                if(!dragon.Alive || FlyingModel(dragon) is not {} model)continue;
                float d=model.Intersect(ray,best);
                if(d>=best || !landscape.CanSeeActor(ray,d,ground))continue;
                best=d;
                SkyHover=dragon;
            }
            if(SkyHover==null || Sim.Allied(Sim.Viewer,SkyHover.Tribe))return false;
            aimingAtDragon=TargetingLightning;
            if(!aimingAtDragon)
                foreach(int i in SelectedAttackers())
                {
                    var f=UnitAt(i);
                    if(f is { Role:UnitRole.Firewarrior, IsAlive:true, IsGhost:false })
                    { aimingAtDragon=true;break; }
                }
            if(!aimingAtDragon)return false;
            spellAim=new Vector2(SkyHover.X,SkyHover.Z);
            HoverCell=new Vector2Int(WrapCell(spellAim.x),WrapCell(spellAim.y));
            pointedGround=null;
            return true;
        }

        private void MarkSky(OrderFlash flash)
        {
            if(flash==OrderFlash.Denied)PlayButton(ButtonNote.Reject);
            SkySignal=(SkyHover,flash,Time.unscaledTime+AcknowledgeSeconds);
        }

        private void AimVolley()
        {
            int count=0;
            foreach(int i in SelectedAttackers())
            {
                var unit=UnitAt(i);
                if(unit.Role!=UnitRole.Firewarrior || unit.IsGhost || !unit.IsAlive ||
                    !Sim.Orders.OrderFocusDragon(unit,SkyHover))continue;
                if(count++==0 && HoverCell.HasValue)followers[i].AcknowledgeMove(HoverCell.Value);
            }
            MarkSky(count>0?OrderFlash.Strike:OrderFlash.Denied);
        }

        private void AimSkyBolt()
        {
            bool approach=HoveredCastTarget==IslandSimulation.CastTarget.OutOfRange;
            bool auto=AutoCastSpells ^ (UnityEngine.InputSystem.Keyboard.current?.altKey.isPressed==true);
            if(HoveredCastTarget==IslandSimulation.CastTarget.Blocked || !Sim.Orders.OrderSkyBolt(SkyHover,auto))
            {
                MarkSky(OrderFlash.Denied);
                return;
            }
            MarkSky(OrderFlash.Magic);
            Targeting=approach && !auto;
        }
    }

    internal sealed partial class IslandHud
    {
        private void DrawFlyingMarkers(float w,float h,float s)
        {
            foreach(var dragon in game.Sim.Angels)
            {
                if(!dragon.Alive || game.FlyingModel(dragon) is not {} model)continue;
                var order=game.SkySignal;
                bool fresh=order.target==dragon && order.until>Time.unscaledTime;
                bool hot=game.SkyHover==dragon;
                float hurt=game.Sim.TickNumber+game.RenderTurnFraction-dragon.HitTurn;
                if(!hot && !fresh && hurt>=24)continue;
                var at=game.Rig.Camera.WorldToScreenPoint(model.Sternum);
                if(at.z<=0)continue;
                var p=GuiPixel(at,s);
                if(!hot && (p.x<0 || p.y<0 || p.x>w || p.y>h))continue;
                float rise=game.Rig.Camera.WorldToScreenPoint(model.Sternum+game.Rig.Camera.transform.up*.59f).y-at.y;
                float width=Mathf.Clamp(rise*1.47f/s,52,92);
                // A visible wing can still be pointed at when the body is
                // outside the viewport. Keep all eight pips on screen.
                var bar=new Rect(Mathf.Clamp(p.x-width*.5f,12,w-width-5),
                    Mathf.Clamp(p.y-Mathf.Max(19,rise/s)-10,12,h-10),width,6);
                Color hue=ChartInk(dragon.Tribe);
                float alpha=hot || fresh?1:1-Mathf.InverseLerp(17,24,hurt);
                Box(In(bar,-1.6f),Fade(Obsidian,alpha));
                Box(bar,Fade(Gilt,alpha));
                Box(In(bar,.75f),Fade(Shell,alpha));
                var fill=In(bar,1);
                float span=fill.width;
                fill.width*=dragon.Life/(float)SummonedAngel.MaxLife;
                bool friend=game.Sim.Allied(dragon.Tribe,game.Sim.Viewer);
                Box(fill,Fade(Color.Lerp(friend?Life:Fire,White,.61f*(1-Mathf.Clamp01(hurt/3))),alpha));
                for(int n=1;n<4;n++)
                    Box(new Rect(fill.x+span*.25f*n,fill.y,1,fill.height),Fade(Obsidian,.81f*alpha));
                paint.Jewel(new Vector2(bar.xMin-5,bar.center.y),7,Fade(hue,alpha));
                // The four bars measure Lightning hits. The amber pips
                // show how many more people the dragon can seize.
                float pitch=span/SummonedAngel.MaxCaptures;
                for(int n=0;n<SummonedAngel.MaxCaptures;n++)
                {
                    var gem=new Vector2(fill.x+(n+.5f)*pitch,bar.y-4.25f);
                    bool lit=n<SummonedAngel.MaxCaptures-dragon.Kills;
                    Tint(Centre(gem,7),paint.Gem,Fade(Obsidian,alpha));
                    Tint(Centre(gem,4.6f),paint.Gem,Fade(lit?Shine:Metal,alpha));
                }
                if(fresh)DrawPulse(p,order.flash,1-(order.until-Time.unscaledTime)/IslandSession.AcknowledgeSeconds);
            }
        }
    }
}
