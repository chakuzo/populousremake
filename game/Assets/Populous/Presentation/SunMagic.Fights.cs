using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal void DrawBodyLight(SunMagic light)
        {
            if (followers==null)return;
            for(int i=0; i<followers.Length && i<=Sim.MyPeopleCount; i++)
                light.Person(UnitAt(i),followers[i]);
            if(enemyViews==null)return;
            for(int i=0; i<enemyViews.Length && i<Sim.OtherPeople.Count; i++)
                light.Person(Sim.OtherPeople[i],enemyViews[i]);
        }
    }

    internal sealed partial class SunMagic
    {
        private enum Contact { Hit, Fire, Land, Spirit, Wall }
        private readonly List<(Vector2 location,float height,int start,float scale,Contact style)> impacts=new();
        private readonly Dictionary<SimUnit,(float time,float weight)> wounded=new();

        private void ListenForFights(bool subscribe)
        {
            if (subscribe)
            {
                sim.PersonHurt+=Hurt;
                sim.MeleeStrike+=Strike;
                sim.BlastThrowStarted+=Scattered;
                sim.LightningThrowSoundDue+=Shocked;
                sim.UnitDied+=Loss;
                sim.PersonLanded+=Landing;
                sim.FirewarriorHit+=Scorch;
                sim.FirewarriorWallHit+=Breach;
            }
            else
            {
                sim.PersonHurt-=Hurt;
                sim.MeleeStrike-=Strike;
                sim.BlastThrowStarted-=Scattered;
                sim.LightningThrowSoundDue-=Shocked;
                sim.UnitDied-=Loss;
                sim.PersonLanded-=Landing;
                sim.FirewarriorHit-=Scorch;
                sim.FirewarriorWallHit-=Breach;
            }
        }

        private void Hurt(SimUnit unit,int damage,bool melee,int previousLife)
        {
            RegisterDamage(unit,previousLife,melee);
            if(melee)return;
            if (unit.IsInsideHut && !unit.InGuardTower || unit.IsInvisible && unit.Tribe!=sim.Viewer) return;
            if (wounded.TryGetValue(unit,out var previous) && sim.TickNumber-previous.time<2) return;
            if (damage<6) return;
            wounded[unit]=(sim.TickNumber,.87f);
            float strength=Lerp(.32f,.99f,Clamp01((float)damage/Max(1,unit.MaxLife)*2.36f));
            float y=Max(unit.AirHeight,unit.Boat?.PassengerHeight ?? 0)*WorldMap.HeightScale+.384f;
            impacts.Add((game.VisibleFooting(unit),y,sim.TickNumber,strength,Contact.Hit));
        }

        private void Landing(float x,float z,int altitude) =>
            impacts.Add((new Vector2(x,z),.037f,sim.TickNumber+1,.61f,Contact.Land));

        private void Loss(SimUnit unit)
        {
            wounded.Remove(unit);
            var view=game.FightingFigure(unit);
            if(view)view.Finish.Fall(unit,sim.TickNumber,!sim.IsFourTribeMatch);
            if(!sim.IsFourTribeMatch && !unit.IsGhost && game.Map.SurfaceHeight(unit.X,unit.Z)<.018f)
                arrivals.Add((new Vector2(unit.X,unit.Z),true,sim.TickNumber+1,unit.Tribe));
            if (!unit.IsGhost) return;
            impacts.Add((new Vector2(unit.X,unit.Z),.14f,sim.TickNumber,.77f,Contact.Spirit));
        }

        private void Breach(FirewarriorShot shot) =>
            impacts.Add((new Vector2(shot.X,shot.Z),shot.Altitude*WorldMap.HeightScale-game.Map.SurfaceHeight(shot.X,shot.Z),
                sim.TickNumber,.75f,Contact.Wall));
        private void Scorch(SimUnit unit) =>
            impacts.Add((game.VisibleFooting(unit),.38f,sim.TickNumber,.64f,Contact.Fire));

        private void WallStrike(PopulousCharacterView view,SimUnit person,DakiniBuilding site)
        {
            Vector3 p=view.GroundPosition;
            if(!InView(p,.1f))return;
            bool spell=person.Role==UnitRole.Shaman;
            float age=Repeat(view.WorkCycle-(spell?.48f:.526f),1)*(spell?10:8);
            if(age>=4.5f)return;
            var aim=view.Footing.StrikeDirection;
            var d=new Vector3(aim.x,0,aim.y);
            if(view.Footing.Indoors)
            {
                // Inside the house the blow dislodges thatch at the eave.
                Dust(p-d*.69f+Y*.75f,age*1.7f,site.X*23+site.Z,.21f,false);
                return;
            }
            var contact=island.StrikePoint(site,p+Y*(spell?.616f:.396f),d.normalized,spell?.696f:.414f);
            float force=Fade(age/4.5f);
            var hue=spell?Ice:Sun;
            Glow(contact,.341f*force,hue,.52f*force);
            Star(contact,.232f*force,Milk,.97f*force,view.WorkCycle);
            if(spell && view.StaffPoint(p,out var tip))
            {
                Ray(tip,contact,.038f,.063f,hue,force*.92f);
                Star(tip,.316f*force,Salt,force);
            }
            Burst(contact,age*2.25f,(int)(site.X+site.Z*127+person.X*41),hue,Milk,.205f,5,1.4f);
            Dust(contact,age*1.84f,site.X*53+site.Z,.157f,false);
        }

        // The fitted ember is opaque and depth tested. Draw the two flickering
        // edges in the island's shared effects mesh, with no per-hand objects.
        private void PalmFire(Vector3 p,float phase,float heat)
        {
            float beat=now*1.24f+phase;
            float size=heat*Lerp(.96f,1.23f,InverseLerp(2.2f,.83f,game.Rig.ZoomScale));
            var axis=Y*(.102f+.012f*Sin(beat))+right*(.019f*Cos(.71f*beat));
            var center=p-forward*.022f;
            Glow(center,.148f*size,Flame,.87f*heat);
            Tile(center+axis*(.44f*size),right*(.067f*size),axis*size,
                new Color(1,.136f,.004f),heat,8.21f,.52f);
            Glow(center,.066f*size,Sun,.94f*heat);
            Glow(center-forward*.017f,.037f*size,Milk,heat,1);
            float t=Repeat(.162f*now+phase,1);
            var rise=Y*(.061f+.119f*t)+right*(.039f*Sin(beat*.7f)*t);
            Glow(p+rise*size,.012f*size,Sun,heat*Sin(t*PI),1);
        }

        internal void Person(SimUnit unit,PopulousCharacterView view)
        {
            if (!view || unit==null)return;
            if (unit.Role==UnitRole.Shaman && !unit.IsAlive && !unit.IsGhost && unit.SoulStart>=0)
                ShamanFarewell(unit);
            if (!unit.IsAlive && unit.SwampDeath>=0 && now-unit.SwampDeath<18)
                Sink(Ground(unit.X,unit.Z),now-unit.SwampDeath);
            if (!view.OnIsland)return;
            if(unit.FoundingTurn>=0 && now<52)JoinCircle(unit,view);
            if(unit.DoorwayClashTurn>=0)AtDoor(unit);
            float hurt=0;
            if (wounded.TryGetValue(unit,out var at))
            {
                hurt=at.weight*Fade((now-at.time)/3.52f);
                if(hurt<=0) wounded.Remove(unit);
            }
            view.BattleLight(hurt);
            if (unit.IsInvisible && unit.Tribe!=sim.Viewer) return;
            if (unit.Role==UnitRole.Spy && unit.Tribe==sim.Viewer && unit.IsAlive && !unit.IsInsideHut &&
                unit.MaskTurn>=0 && now>=unit.MaskTurn && now-unit.MaskTurn<9 && InView(view.GroundPosition,.11f))
                ChangeOfDress(view.GroundPosition,unit.DisplayTribe,(now-unit.MaskTurn)/9);
            if (view.Flight.Tumble)Scuff(view);
            if(unit.IsAlive && (unit.SwingTarget!=null || unit.ContactTurn>=0 && now-unit.ContactTurn<2))
                StrokePath(unit,view);
            if(unit.WorkAction==HutWorkAction.Chop && unit.Source is { IsLoose:false } tree &&
                unit.IsAlive && view.BeganStroke(now,out var head,out float contact))
                Hew(view,tree,head,contact);
            else if(view.Passing.Job.Working && unit.IsAlive && view.BeganStroke(now,out head,out contact))
                TapWall(view,head,contact);
            if (unit.DisplayRole(sim.Viewer)==UnitRole.Firewarrior && unit.IsAlive && !unit.IsInvisible && !unit.IsDying &&
                !unit.Imprisoned && !unit.IsGhost && InView(view.GroundPosition,.12f) && view.Sculpture &&
                view.Sculpture.PalmLights(out var leftPalm,out var rightPalm,out var heat))
            {
                PalmFire(leftPalm,.82f,heat);
                PalmFire(rightPalm,4.39f,heat);
            }
            if (unit.Role==UnitRole.Shaman && unit.IsAlive && !unit.IsInvisible && !unit.IsDying && !unit.Imprisoned)
            {
                if(view.Founding)FoundingStaff(view);
                else StaffGlint(view);
            }
            if (view.StrikingWall && unit.HittingBuilding && unit.BuildingTarget!=null && view.WorkCycle>=0)
                WallStrike(view,unit,unit.BuildingTarget);
            if(unit.ScorchedAt>=0 && now-unit.ScorchedAt<42 && InView(view.GroundPosition,.16f))
                BurningFlight(view,unit);
            if(unit.GroundBurnUntil>now && unit.IsAlive && InView(view.GroundPosition,.13f))
                FireCone(view.GroundPosition+Y*.07f,.589f,Clamp01((unit.GroundBurnUntil-now)*.46f),unit.GroundBurnUntil,false);
            float recent=unit.ConversionFlashTurn<0 ? 999f : now-unit.ConversionFlashTurn;
            bool charmed=sim.IsHypnotised(unit);
            if(!unit.IsShielded && !unit.IsBloodlusted && recent>15 && !unit.IsGhost && !charmed && !unit.IsInvisible &&
                now-unit.SpellContactTurn>=15 && now-unit.RevealedTurn>=9) return;
            var p=view.GroundPosition;
            if (!InView(p,.11f)) return;
            var heart=p+Y*(unit.Role==UnitRole.Shaman?.42f:.326f);
            if (unit.IsAlive && unit.IsShielded && !unit.IsInvisible)
                Aegis(unit,heart);
            if(unit.IsAlive)Blessing(unit,p,heart,charmed);
            if(recent>=0 && recent<15)
            {
                float t=recent/15;
                Glow(heart,.87f,Sun,Fade(t));
                Star(heart+Y*(t*.88f),.38f,Milk,Fade(t)*1.36f,t*1.99f);
                Circle(p+Y*(.073f+t*.82f),.31f,.044f,Milk,Fade(t)*1.21f,false,now*.63f,4.11f,.17f,16);
            }
        }

        // An owner-only flourish. Other tribes see just the copied outfit.
        private void ChangeOfDress(Vector3 p,Tribe owner,float t)
        {
            var ink=Color.Lerp(IslandHud.TribeInk(sim.BannerFor(owner)),Milk,.19f);
            float envelope=Sin(PI*Sqrt(t));
            for(int j=0;j<3;j++)
            {
                float angle=j*Tau/3+t*4.8f;
                var stem=p+Y*(.057f+.53f*t);
                var tip=stem+Radial(angle)*(.21f+.05f*envelope);
                Ray(stem+Radial(angle-.74f)*.23f-Y*.09f,tip,.06f,.02f,ink,0,envelope*1.14f);
                Glow(tip,.143f,ink,envelope);
                Glow(tip,.039f,Milk,envelope,1);
            }
            Glow(p+Y*(.21f+t*.23f),.34f+.24f*t,ink,Fade(t)*.82f,4);
        }

        partial void DrawFights()
        {
            ReadHealth();
            DrawExchanges();
            Blowback();
            game.DrawBodyLight(this);
            GatherWood();
            DrawTransport();
            for(int i=0;i<sim.FirewarriorShots.Count;i++)
            {
                var shot=sim.FirewarriorShots[i];
                var a=High(shot.PreviousX,shot.PreviousZ,shot.PreviousAltitude);
                var b=High(shot.X,shot.Z,shot.Altitude);
                var p=Vector3.Lerp(a,b,game.RenderTurnFraction);
                if (!InView(p)) continue;
                var tail=p-(b-a).normalized*.85f;
                Ray(tail,p,.017f,.156f,Flame,0,1.47f,false,.54f);
                Ray(tail,p,.009f,.066f,Sun,0,1.52f);
                Glow(p,.52f,Flame,1.37f);
                Glow(p,.105f,Milk,1.27f,1);
            }
            for(int i=impacts.Count-1;i>=0;i--)
            {
                var (loc,height,start,scale,style)=impacts[i];
                float age=now-start;
                if(age>=16) { impacts.RemoveAt(i);continue; }
                if(age<0)continue;
                var p=Ground(loc.x,loc.y)+Y*height;
                if(!InView(p,.11f)) continue;
                int seed=start+FloorToInt(loc.x*37+loc.y*17);
                if(style==Contact.Land)
                {
                    Dust(p,age,seed,scale,false);
                    continue;
                }
                if(style==Contact.Spirit)
                {
                    float t=age/16;
                    Ray(p,p+Y*1.8f,.29f,.054f,Dream,Fade(t)*1.4f,.03f);
                    Circle(p+Y*t,.284f*Fade(t),.044f,Salt,Fade(t),false,now*.27f,5.42f,.34f,18);
                    Glow(p+Y*(t*1.21f),.69f,Dream,Fade(t)*1.4f);
                    continue;
                }
                bool spark=style==Contact.Hit;
                var hue=spark ? Sun : Flame;
                float flash=Fade(age/(spark ? 3.41f : 6.53f));
                Glow(p,scale*(spark?.81f:1.61f),hue,flash*1.56f,0,.38f);
                Star(p,scale*.81f,Milk,flash*1.36f,Noise(seed)*2.8f);
                Burst(p,age*(spark ? 1.7f : 1.08f),seed,hue,Milk,scale*.69f,spark ? 7 : 14);
            }
        }

        private void Dust(Vector3 p,float age,int seed,float size,bool water)
        {
            if (age>9) return;
            float t=age/9;
            for (int n=0;n<7;n++)
            {
                var q=p+Radial(Tau*n/7+seed)*((.17f+.71f*Out(t))*size)+Y*(t*size*(.17f+.42f*Noise(seed+n)));
                Glow(q,(.183f+.49f*t)*size,water ? Ice : new Color(.70f,.52f,.31f),Fade(t)*.72f,4,water?.46f:1);
            }
            // A few grains fall back sooner than the haze. Keep this distinct
            // from the command marker, which must always belong to the player.
            for(int n=0;n<8;n++)
            {
                int s=seed+n*37;
                float a=t*(1.03f+Noise(s+3));
                if(a>=1) continue;
                Vector3 dir=Radial(n*2.395f+seed+Noise(s)*.65f);
                float radius=size*(.014f+.035f*Noise(s+2));
                var grain=Project(p+dir*(.12f+(.4f+.75f*Noise(s))*a*size),
                    .018f+size*a*(1-a)*(.68f+Noise(s+1)*.84f));
                Tile(grain,right*radius,up*radius,Sand,Fade(a)*.94f,7,.91f);
            }
        }
    }
}
