using UnityEngine;
using static UnityEngine.Mathf;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private readonly Rect[] spellHomes=new Rect[22];
        private readonly int[] lastShots=new int[22];
        private readonly float[] chargeLight=new float[22];
        private IslandSimulation shownIsland;

        // Use precisely the tiles drawn on the last repaint. DrawSunCourt
        // clears this array even when a different tab or the globe is open.
        internal int HoveredRune(Vector2 pointer)
        {
            var sim=game.Sim;
            if(sim!=shownIsland || game.ArenaView || QueryActive || game.SelectionBox.HasValue ||
                sim.SkirmishEnded || !sim.MyShaman.IsAlive || sim.MyShaman.IsDying ||
                Coastal && (BuildingsOpen || followersOpen || Spectating))return 0;
            var point=GuiPixel(pointer,Scale);
            for(int id=2;id<spellHomes.Length;id++)
            {
                if(!spellHomes[id].Contains(point))continue;
                if(id==(int)IslandSpell.Armageddon || sim.OnShores && ShoreRules.ShrineOnly(id) && !sim.Claimed(sim.Viewer,id) ||
                    sim.IsFourTribeMatch && BonusLocked(id,sim.SpellShots(id)))return 0;
                return id;
            }
            return 0;
        }

        // The dark band pays for one cast in ten steps. Between steps,
        // the light band sweeps the remaining track, then starts again
        // from the new edge. The top dots alone count available casts.
        private const int ChargeSteps=10;
        private readonly ChargeDisplay[] payments=new ChargeDisplay[22];
        private struct ChargeDisplay
        {
            private float from,paid,changed,last;
            internal float Show(float balance,float now,bool moving)
            {
                float shown=Lerp(from,paid,Clamp01((now-changed)/.18f));
                if(!moving || now-last>.3f || balance<paid)from=paid=balance;
                else if(paid!=balance)
                {
                    from=shown;
                    changed=now;
                    paid=balance;
                }
                last=now;
                return Lerp(from,paid,Clamp01((now-changed)/.18f));
            }
        }

        private static (float paid,float light) ChargeBands(float fraction)
        {
            float value=Clamp01(fraction)*ChargeSteps;
            int steps=FloorToInt(value);
            float paid=(float)steps/ChargeSteps;
            return (paid,(1-paid)*(value-steps));
        }

        private void DrawCharge(Rect bar,int id,float balance,bool charging,bool full)
        {
            if(!charging && balance<=0)return;
            float value=payments[id].Show(full?1:balance,Time.unscaledTime,charging && !full);
            var (paid,light)=ChargeBands(value);
            float edge=Max(.75f,bar.height*.18f);
            Box(In(bar,-edge),Tone(0x381e10));
            Box(bar,charging?Tone(0x173c5e):Tone(0x533724));
            var part=bar;
            if(paid>0)
            {
                part.width=bar.width*paid;
                Box(part,charging?Tone(0x1472bd):Tone(0x996633));
                part.height=edge;
                Box(part,charging?Tone(0x62b9ed):Burnished);
            }
            if(light>0)
            {
                part=new Rect(bar.x+bar.width*paid,bar.y,bar.width*light,bar.height);
                Box(part,charging?Tone(0x8bddff):Tone(0xdeba7d));
                part.height=edge;
                Box(part,charging?White:Bone);
            }
            if(paid>0 && paid<1)
                Box(new Rect(bar.x+bar.width*paid-edge,bar.y,edge,bar.height),Fade(Deep,.52f));
            if(!charging)return;
            // A recessed lapis stud keeps an empty or full enabled slot
            // recognisable even if it isn't currently receiving mana.
            float d=bar.height*1.07f;
            Tint(Centre(new Vector2(bar.x-d*.72f,bar.center.y),d+edge*2),paint.Gem,Fired);
            Tint(Centre(new Vector2(bar.x-d*.72f,bar.center.y),d),paint.Gem,Tone(0x8de3ff));
        }

        private void ReadyFlash(Rect r,int id,int shots)
        {
            if(!Painting)return;
            spellHomes[id]=r;
            float turn=game.Sim.TickNumber+game.RenderTurnFraction;
            if (shots>lastShots[id] && lastShots[id]>=0)chargeLight[id]=turn+8;
            lastShots[id]=shots;
            float flash=Clamp01((chargeLight[id]-turn)/8);
            if(flash<=0 || shots<1)return;
            var fire=Fade(Shine,flash);
            Rim(In(r,1),fire,flash*3);
            Tint(Centre(new Vector2(r.xMax-8,r.y+9),52*flash),paint.Falloff,fire);
            Tint(new Rect(r.x-5,r.yMax-5-r.height*(1-flash),r.width+10,15),paint.Glint,fire);
        }

        private void DrawSunBlessings(float width,float height,Rect deck)
        {
            if(!Painting || DialogOpen || WorldView || game.ArenaView)return;
            var sim=game.Sim;
            void Head(StoneHead shrine,IslandSpell spell,Color light)
            {
                if(shrine==null || shrine.RewardOwner!=game.Sim.Viewer || shrine.DiscoveryTurn is not int born)return;
                Reveal(shrine.X,shrine.Z,born,shrine.RewardTurn,(int)spell,light);
            }
            Head(sim.Head,IslandSpell.LandBridge,Shine);
            Head(sim.LightningHead,IslandSpell.Lightning,Mana);
            Head(sim.FirestormHead,IslandSpell.Firestorm,Fire);
            Head(sim.AngelHead,IslandSpell.AngelOfDeath,Mana);
            Head(sim.VolcanoHead,IslandSpell.Volcano,Fire);
            if(sim.Vault is KnowledgeVault vault && vault.DiscoveryTurn is int start)
                Reveal(vault.X,vault.Z,start,vault.RewardTurn,0,Tone(0x58ffdf));

            void Reveal(int x,int z,int birth,int release,int id,Color light)
            {
                float age=sim.TickNumber+game.RenderTurnFraction-birth;
                if (age<0 || age>=release-birth)return;
                Vector3 p=game.WorldPoint(x,z)+Vector3.up*(id==0?3.57f:2.13f);
                var projected=game.Rig.Camera.WorldToScreenPoint(p);
                var from=GuiPixel(projected,Scale);
                bool on=projected.z>0 && from.x>=0 && from.x<width && from.y>38 && from.y<(Coastal?height:deck.y);
                var aim=id==0 ? new Vector2(deck.x+252,deck.y+62):
                    Coastal && (BuildingsOpen || followersOpen || spellHomes[id].width<=0) ? Rail(67,131,64,37).center :
                    spellHomes[id].width>0 ? spellHomes[id].center : deck.position+new Vector2(94,26);
                // Repeat income must never sweep through a distant fight.
                bool repeat=(IslandSpell)id switch
                {
                    IslandSpell.LandBridge=>sim.HasCastLandBridge || sim.LandBridgeCharges>0,
                    IslandSpell.Lightning=>sim.LightningCharges>0,
                    _=>false
                };
                if(repeat || !on && id!=0)
                {
                    float f=Clamp01(1-(release-birth-age)/9);
                    if(f<=0)return;
                    var arrival=aim-Vector2.up*(24+(1-f)*73);
                    Tint(Centre(arrival,74),paint.Falloff,Fade(light,.72f*f));
                    paint.Jewel(arrival,24*Sin(PI*f),White);
                    return;
                }
                if(!on)from=new Vector2(aim.x,height*.39f);
                // A nearby altar can be active for several seconds while the spell
                // gathers. Only the final sweep crosses the player's view.
                int duration=release-birth;
                float flight=Min(26,duration);
                float u=Clamp01(1-(duration-age)/flight);
                if(u<=0 && !on)return;
                Vector2 mid=new Vector2(Lerp(from.x,width*.5f,.48f),Clamp(from.y-107,113,height*.39f));
                Vector2 Arc(float t)
                {
                    float curve=SmoothStep(0,1,t);
                    return Vector2.Lerp(Vector2.Lerp(from,mid,curve),
                        Vector2.Lerp(mid,aim,curve),curve*curve)-Vector2.up*(Sin(t*PI)*26);
                }
                var point=Arc(u);
                float amount=(u==0 ? SmoothStep(0,1,age/5) : SmoothStep(0,1,age/2.7f));
                float size=(42+59*Pow(Clamp01(Sin(u*PI)),1.6f))*amount;
                if(!on)size*=SmoothStep(0,1,u/.21f);
                if(size<1)return;
                var hue=Color.Lerp(light,White,.23f);
                for(int k=15;k>=1 && u>0;k--)
                {
                    float t=Max(0,u-.012f*k);
                    Vector2 q=Arc(t);
                    float f=(16-k)/16f;
                    Tint(Centre(q,26*f),paint.Falloff,Fade(light,.4f*f));
                    if((k&1)==0)paint.Jewel(q+new Vector2(Sin(k+age),Cos(k*17+age))*size*.26f,9*f,Fade(White,f));
                }
                Tint(Centre(point,size*2.12f),paint.Falloff,Fade(light,.72f));
                Tint(Centre(point,size*1.58f),paint.Disk,Obsidian);
                Tint(Centre(point,size*1.57f),paint.Edge,hue);
                Tint(Centre(point,size*1.42f),paint.Circle,Shine);
                var tile=Centre(point,size*.94f);
                if(id==0)paint.Art(tile,paint.Shrines,2);
                else SpellPicture(tile,id,1);
                Rim(tile,Shine,2);
                for(int i=0;i<8;i++)
                {
                    float a=PI*i*.25f+age*.124f;
                    var at=point+new Vector2(Cos(a),Sin(a))*size*.747f;
                    paint.Jewel(at,size*(i%2==0?.136f:.068f),i%2==0?White:hue);
                }
            }
        }
    }
}
