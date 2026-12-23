using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private sealed class Spell
        {
            public int Model, Start, Seed;
            public Tribe Owner;
            public LandBridgeFlight Flight;
            public FollowerSpellCast Influence;
            public GroundSpellCast Ground;
            public SwarmCast Swarm;
            public Vector3 PreviousCloud;
            public WildConversion Convert;
            public FireDisasterCast Fire;
            public Vector2 Target;
            public int Impact => Start+Flight.ReleaseTurn;
            public int Pulse => Influence?.PulseTurn ?? Impact;
            public int Duration => Model switch
            {
                5 => SwarmCast.Duration, 8 or 16 => 244, 14 => 128, 10 => 72,
                12 => 52, 17 => Convert.ExpiresAt==int.MaxValue ? 128 : Convert.ExpiresAt-Impact+8,
                13 or 21 => 45, 18 => 61, _ => 26
            };
        }

        private readonly List<Spell> spells=new();
        private static readonly Color Mist=new(.12f,.98f,.85f);
        private static readonly Color Slime=new(.39f,1,.105f);
        private static readonly Color Dream=new(.63f,.26f,1);
        private static readonly Color Rose=new(1,.127f,.56f);
        private static readonly Color Rust=new(.91f,.36f,.043f);
        private static readonly Color Sand=new(.93f,.72f,.37f);

        private static Color Aura(int model) => model switch
        {
            4 => Ice, 5 => Sun, 6 => Mist, 7 => Rose, 8 => Flame, 9 => Dream, 10 => Ice,
            11 => Slime, 12 => Mist, 13 => new Color(.72f,.036f,.295f), 14 => Rust, 15 => Sand,
            16 => Flame, 17 => Sun, 18 => Rose, 19 => Spark, 20 => new Color(1,.024f,.054f),
            21 => Dream, _ => Salt
        };

        partial void MoreSpells(bool subscribe)
        {
            if(subscribe)
            {
                sim.SwarmStarted+=Bees;
                sim.ConvertStarted+=Awaken;
                sim.SummonStarted+=Touch;
                sim.MeteorStarted+=RememberMeteor;
                sim.EnchantmentStarted+=Touch;
                sim.HypnotismStarted+=Touch;
                sim.ExceptionalStarted+=Touch;
                sim.HazardStarted+=Touch;
                sim.GroundSpellStarted+=Break;
                sim.FireDisasterStarted+=Burn;
                sim.FlattenStarted+=Level;
                sim.BridgeAimed+=Span;
            }
            else
            {
                sim.SwarmStarted-=Bees;
                sim.ConvertStarted-=Awaken;
                sim.SummonStarted-=Touch;
                sim.MeteorStarted-=RememberMeteor;
                sim.EnchantmentStarted-=Touch;
                sim.HypnotismStarted-=Touch;
                sim.ExceptionalStarted-=Touch;
                sim.HazardStarted-=Touch;
                sim.GroundSpellStarted-=Break;
                sim.FireDisasterStarted-=Burn;
                sim.FlattenStarted-=Level;
                sim.BridgeAimed-=Span;
            }
        }
        private Spell Track(int model,Tribe tribe,int turn,LandBridgeFlight path,float x,float z)
        {
            var s=new Spell { Model=model,Owner=tribe,Start=turn,Flight=path,Target=new Vector2(x,z),
                Seed=turn*17+model*37+(int)tribe*103 };
            spells.Add(s);
            return s;
        }

        // Use the cast that was actually released. Selection and the toolbar
        // can both change during a gesture, and other tribes have no toolbar.
        internal IslandSpell Gesture(Tribe owner)
        {
            int recent=sim.TickNumber-11;
            IslandSpell gesture=default;
            for(int i=spells.Count-1;i>=0;i--)
            {
                Spell s=spells[i];
                if(s.Owner!=owner || s.Start<recent)continue;
                recent=s.Start;
                gesture=(IslandSpell)s.Model;
                break;
            }
            for(int i=flares.Count-1;i>=0;i--)
            {
                var s=flares[i];
                if(s.Owner!=owner || s.GroundBurst || s.StartTurn<recent)continue;
                recent=s.StartTurn;
                gesture=IslandSpell.Blast;
                break;
            }
            for(int i=bolts.Count-1;i>=0;i--)
                if(bolts[i].Owner==owner && bolts[i].StartTurn>=recent)return IslandSpell.Lightning;
            return gesture;
        }

        private void Bees(SwarmCast s)
        {
            var cast=Track(5,s.Owner,s.StartTurn,s.Flight,s.TargetX,s.TargetZ);
            cast.Swarm=s;
            cast.PreviousCloud=new Vector3(s.X,s.Altitude,s.Z);
        }

        internal void RememberClouds()
        {
            for(int i=0;i<spells.Count;i++)
            {
                var cast=spells[i];
                var s=cast.Swarm;
                if(s!=null)cast.PreviousCloud=new Vector3(s.X,s.Altitude,s.Z);
            }
        }
        private void Awaken(WildConversion s) => Track(17,s.Owner,s.StartTurn,s.Flight,s.X,s.Z).Convert=s;
        private void RememberMeteor(SpellMeteor meteor) => Touch(meteor.Cast);

        private void Touch(FollowerSpellCast s)
        {
            // During restore the meteor is replayed independently. The cast can
            // still be pending or it can have already discharged.
            if(s.Meteor!=null)
                foreach(var active in spells)if(active.Influence==s)return;
            Track(s.Model,s.Owner,s.StartTurn,s.Flight,s.X,s.Z).Influence=s;
        }
        private void Break(GroundSpellCast s) => Track(s.Model,s.Fire.Owner,s.StartTurn,s.Flight,s.X,s.Z).Ground=s;
        private void Burn(FireDisasterCast s) => Track(s.Model,s.Fire.Owner,s.StartTurn,s.Flight,s.X,s.Z).Fire=s;
        private void Level(FlattenCast s) => Track(15,s.Owner,s.StartTurn,s.Flight,s.X,s.Z);
        private void Span(LandBridgeFlight path,float x,float z) => Track(12,sim.Viewer,sim.TickNumber,path,x,z);

        partial void DrawSpells()
        {
            for(int i=spells.Count-1;i>=0;i--)
            {
                var s=spells[i];
                float age=now-s.Pulse;
                if (age>s.Duration || s.Swarm?.Dispersed==true || s.Fire?.Dispersed==true ||
                    s.Ground?.Dispersed==true) { spells.RemoveAt(i); continue; }
                var origin=s.Flight.LaunchPoint;
                var from=Ground(origin.x,origin.z);
                if (s.Influence!=null) s.Target=new Vector2(s.Influence.X,s.Influence.Z);
                if (s.Swarm!=null) s.Target=new Vector2(s.Swarm.TargetX,s.Swarm.TargetZ);
                var to=Ground(s.Target.x,s.Target.y);
                var hue=Aura(s.Model);
                float t=now-s.Start;
                if (!s.Flight.IsDeflected && t<sim.CastingTurns)
                    Channel((IslandSpell)s.Model,s.Owner,from,t/s.Flight.Windup,hue,Color.Lerp(hue,Salt,.74f));
                if (now<s.Impact) continue;
                if (s.Swarm!=null) Colony(s,age,s.Seed);
                if(s.Influence?.Meteor!=null)
                {
                    Descent(s,to,age);
                    continue;
                }
                if (!InView(to,.55f) && s.Fire==null) continue;
                if (s.Fire!=null) Erupt(s.Fire,age,s.Seed);
                if (s.Ground!=null) Rupture(s.Ground,age,s.Seed);
                if (age<0)
                {
                    float gather=Out((now-s.Impact)/Max(1,s.Pulse-s.Impact));
                    Circle(to,1.18f-gather,.08f,hue,.86f,true,now*.16f,Tau*.87f);
                    Glow(to+Y*.25f,.75f,hue,.47f+gather*.25f);
                    continue;
                }
                if (age<16 && s.Model!=8) Arrival(s,to+Y*.15f,hue,age);
                if(s.Model is 6 or 7 or 9 or 18 or 19 or 20)
                    Enchant(s,to,hue,age);
                if(s.Model==17) Bless(s,to,age);
                if(s.Model==15 && age<21) Flatten(to,age);
                if(s.Model==12) RaiseBridge(from,to,age);
            }
            DrawBridgeSpray();
            for(int i=0;i<sim.Hazards.Count;i++)
            {
                var hazard=sim.Hazards[i];
                if (hazard.Finished) continue;
                float age=now-hazard.Cast.ImpactTurn;
                if (age<0) continue;
                if (hazard.Cast.Model==4) Vortex(hazard,age);
            }
            DrawWindfall();
            DrawMarshes();
        }

        private void Arrival(Spell s,Vector3 p,Color hue,float age)
        {
            float t=age/9;
            float radius=s.Model switch { 4 or 14 or 16 => 1.84f, 12=>.69f,18=>3.35f,_=>1.25f };
            Circle(p,.09f+Out(t)*radius,.101f,hue,Fade(t)*1.45f);
            Circle(p,.06f+Out(t)*radius,.03f,Salt,Fade(t)*.95f);
            Glow(p,1.43f,hue,Fade(t)*1.62f,0,.49f);
            var hot=Color.Lerp(hue,Salt,.62f);
            Star(p+Y*.14f,.83f,hot,1.42f*Fade(t*1.46f),-.31f);
            Burst(p,age,s.Seed,hue,hot,.78f,19,.81f);
        }

        private void Enchant(Spell s,Vector3 p,Color hue,float age)
        {
            float time=age/(s.Model==18 ? 54 : 19f);
            if (time>=1) return;
            float r=s.Model switch { 18=>5.34f, 7=>2.44f, _=>1.69f };
            int count=s.Model==9 ? 7 : 3;
            float height=s.Model==18 ? 3.84f : .99f;
            var basePos=p+Y*.115f;
            if (s.Model==19)
            {
                Glow(basePos+Y*.28f,r*Out(time*2f),Ice,.54f*Fade(time),5);
                return;
            }
            for (int j=0;j<count;j++)
            {
                float turn=Tau*(time+j/(float)count);
                var floor=basePos;
                if (s.Model==9) floor+=Radial(j*Tau/count)*(.73f*Out(time*2));
                float radius=s.Model==9 ? .22f : r*Out(time*3)*(.27f+.73f*Fade(time));
                if (s.Model==7) radius=.24f+1.92f*Fade(time);
                if (s.Model==6) height=-.65f;
                if (s.Model==20) { height=1.52f; radius=r*time; }
                Vector3 centre=floor+Y*((s.Model==6?.81f:0)+height*time*.65f);
                Circle(centre,radius,.084f,hue,1.23f*Fade(time),false,turn,4.13f,height*.58f,24);
                Vector3 w=floor+Radial(turn)*radius;
                Ray(w,w+Y*Abs(height)*Out(time*2),.148f,.015f,hue,Fade(time)*1.36f,.03f);
                Glow(w+Y*(time*Abs(height)),.25f,hue,.7f*Fade(time));
            }
            if(s.Model==18)
            {
                var high=basePos+Y*height*1.55f;
                Ray(basePos,high,.55f,.17f,hue,Fade(time)*1.72f,.054f);
                Ray(basePos,high,.14f,.017f,Salt,Fade(time)*1.46f,.045f);
            }
        }

        private void Bless(Spell s,Vector3 p,float age)
        {
            float life=Clamp01((s.Duration-age)/9)*Out(age/4);
            float r=WildConversion.Radius;
            for(int j=0;j<3;j++)
            {
                float a=age*.117f+j*Tau/3;
                Circle(p,r,.037f,Sun,.76f*life,true,a,1.82f,0,18);
            }
            for (int i=0;i<22;i++)
            {
                float f=Repeat(age/17+Noise(s.Seed+i),1);
                var q=Project(p+Radial(i*2.4f+age*.026f)*(r*(1-.41f*f)),.06f+f*f*1.44f);
                Star(q,.137f,Milk,life*Sin(PI*f),f*.76f);
            }
            Glow(p+Y*.43f,.96f,Sun,life*.57f);
            Ray(p,p+Y*1.74f,.33f,.047f,Sun,life*.76f,.01f);
            Star(p+Y*(.76f+.12f*Sin(age*.26f)),.63f,Milk,life,0);
        }
    }
}
