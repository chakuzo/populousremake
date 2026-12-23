using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private WorldLandscape island;
        private readonly List<WoodSource> kindled=new();
        private readonly List<(Vector2 at,bool water,int born,Tribe owner)> arrivals=new();
        private static readonly Color Coal=new(.083f,.045f,.053f);
        private static readonly Color Ash=new(.32f,.265f,.239f);

        private void VillageEvents(bool attach)
        {
            if(attach)
            {
                island=GetComponent<WorldLandscape>();
                sim.TimberIgnited+=Kindle;
                foreach(var source in sim.WoodSources)
                    if(source.BurnTurn>=0 && sim.TickNumber-source.BurnTurn<84)Kindle(source);
                sim.DrowningStarted+=Splash;
                sim.ReincarnationStarted+=Welcome;
                if(sim.IsFourTribeMatch)
                    foreach(var wave in sim.ReincarnationsSince(sim.TickNumber-36))
                        arrivals.Add((new Vector2(wave.x,wave.z),false,wave.start,wave.owner));
            }
            else
            {
                sim.TimberIgnited-=Kindle;
                sim.DrowningStarted-=Splash;
                sim.ReincarnationStarted-=Welcome;
            }
        }

        private void Kindle(WoodSource wood)=>kindled.Add(wood);

        private void Splash(SimUnit person)=>
            arrivals.Add((new Vector2(person.X,person.Z),true,sim.TickNumber,person.Tribe));

        private void Welcome(Tribe owner,float x,float z)=>
            arrivals.Add((new Vector2(x,z),false,sim.TickNumber,owner));

        private void Settlement()
        {
            if(sim.IsFourTribeMatch && !sim.ArmageddonActive)VillageLife();
            if(now<79 && !sim.ArmageddonActive)
            {
                LightTheCourt();
                if(sim.IsFourTribeMatch && now<IslandSimulation.OpeningCircleTurn)
                    for(int side=0;side<sim.TribeSlots;side++)
                    {
                        Tribe tribe=(Tribe)side;
                        if(!sim.ActiveTribe(tribe))continue;
                        var home=sim.TribalOrigin(tribe);
                        var at=Ground(home.x,home.z);
                        if(InView(at,.44f))FirstLight(at,now-IslandSimulation.OpeningCircleTurn,tribe,true);
                    }
            }
            for(int i=arrivals.Count-1;i>=0;i--)
            {
                var (at,water,turn,owner)=arrivals[i];
                float age=now-turn;
                if(age>=(water?16:36))
                {
                    arrivals.RemoveAt(i);
                    continue;
                }
                var p=Ground(at.x,at.y);
                if(age<0 || !InView(p,.43f))continue;
                if(water)Spray(p+Y*.044f,age);
                else
                {
                    bool opening=turn==IslandSimulation.OpeningCircleTurn;
                    FirstLight(p,opening?age:age-IslandSimulation.ReturnLead,owner,opening);
                }
            }
            for(int i=kindled.Count-1;i>=0;i--)
            {
                var wood=kindled[i];
                float t=now-wood.BurnTurn;
                if(t>84 || wood.BurnTurn<0) { kindled.RemoveAt(i); continue; }
                var p=Ground(wood.X,wood.Z);
                if(!InView(p))continue;
                float strength=Out(t/9)*Fade((t-50)/34);
                FireCone(p,.83f,strength,wood.BurnTurn+i*27,true);
                FireCone(p+Y*.32f,.65f,strength,wood.BurnTurn+123,false);
            }
            for(int i=0;i<sim.RaisedBuildings.Count;i++)
            {
                var site=sim.RaisedBuildings[i];
                float age=now-site.BurnStartTurn,loss=now-site.LastVisualLossTurn;
                if(age>=140 && loss>310)continue;
                var pivot=island.WallPivot(site);
                var foot=Ground(pivot.x,pivot.y);
                if(!InView(foot,.4f))continue;
                int seed=53*site.X+127*site.Z;
                if(loss>=0 && loss<21)DustOff(foot,loss,seed,site.Destroyed);
                float heat=Out(age/8)*Fade((age-100)/37);
                float smoke=Fade((loss-87)/220);
                if(heat<=0 && smoke<=0)continue;
                // The procedural buildings have different rooflines and change
                // height with every physical stage. Follow the active roof.
                float height=site.Model switch {4=>2.48f,19=>1.65f,17=>.93f,_=>1.64f};
                Vector3 roof=foot+Y*(height*Lerp(.25f,1,site.Stage*.25f));
                if(!site.Destroyed && site.Settlement!=null &&
                    island.TryVillageRoof(site.Settlement.Construction,out var top))roof=top;
                if(site.Destroyed)roof=foot+Y*.163f;
                float rise=Max(.13f,roof.y-foot.y);
                float spread=site.Model==4?.29f:site.Model==17?.203f:.497f;
                var p=roof-Y*(rise*.29f);
                if(heat>0)
                {
                    int count=site.Model==17?2:4;
                    for(int j=0;j<count;j++)
                    {
                        var dir=Radial(Tau*j/count+seed);
                        Vector3 at=p+dir*(spread*(.58f+.74f*Noise(seed+j)));
                        float scale=.59f+Noise(seed+j+6)*.42f;
                        FireCone(at,scale,heat,seed+j*19,j==0);
                        if(!site.Destroyed && j%2==0)
                            FireCone(foot+dir*(spread*1.57f)+Y*.22f,scale*.8f,heat,seed-j-17,false);
                    }
                }
                if(smoke>0)Chimney(p,.92f,seed+375,smoke*(site.Destroyed?.73f:.44f));
            }
        }

        private void DustOff(Vector3 p,float age,int seed,bool ruin)
        {
            float strength=ruin?1:.76f;
            for(int i=0;i<(ruin?19:11);i++)
            {
                int k=seed+i*7;
                float t=(age-Noise(k)*3.2f)/(10+7*Noise(k+1));
                if(t<=0 || t>=1)continue;
                Vector3 dir=Radial(i*2.4f);
                float travel=(.6f+Noise(k+2))*Out(t);
                var q=Project(p+dir*(.34f+travel*strength),.08f+(.47f+.46f*Noise(k+4))*t);
                float size=.159f+.55f*t;
                Tile(q,right*size,up*size,Color.Lerp(Ash,new Color(.693f,.472f,.299f),Noise(k+5)),
                    Sin(PI*Sqrt(t))*.62f*strength,9+Noise(k)*.61f,.97f);
                if(t<.63f)
                {
                    q=Project(p+dir*(.51f+travel),.18f+Sin(t*4.92f)*.315f);
                    Tile(q,right*(.038f+.048f*Noise(k)),up*.046f,Coal,.85f,7,1);
                }
            }
        }

        private void Chimney(Vector3 p,float size,int seed,float alpha)
        {
            if(alpha<=.01f)return;
            for(int i=0;i<9;i++)
            {
                float t=Repeat(now*.031f+i/9f+Noise(seed),1);
                float strength=Sin(PI*Sqrt(t))*alpha;
                var wind=new Vector3(.52f+.29f*Sin(now*.059f+t*4+seed),0,.21f);
                var centre=p+size*(Y*(.22f+2.17f*t)+wind*t*t+Radial(i*2.41f)*(.118f+.087f*t));
                float r=size*(.188f+.544f*t);
                var ink=Color.Lerp(Coal,Ash,t*t);
                Tile(centre,right*r,up*(r*1.29f),ink,.87f*strength,9+Noise(i+seed)*.62f,1);
            }
        }

        private void FireCone(Vector3 p,float size,float strength,int seed,bool smoke)
        {
            if(strength<.004f)return;
            float h=size*(.36f+.64f*strength);
            if(smoke)Chimney(p,h,seed,strength);
            Glow(p+Y*(h*.21f),size*.97f,Flame,.93f*strength);
            for(int j=0;j<5;j++)
            {
                int k=seed+j*17;
                var radial=Radial(k*2.555f);
                float t=now*(.73f+.16f*Noise(k+3))+k;
                var centre=p+radial*(size*.139f);
                float l=h*(.263f+.157f*Noise(k+2)+.059f*Sin(t));
                var axis=(Y+right*(.273f*Sin(t*.75f)))*l;
                var q=centre+axis*.67f;
                // One flame sheet faces the camera, the others cross in the
                // world. Wisps still read when looking down into the crown.
                var rim=j==0?right:Radial(j*.739f+k);
                Tile(q,rim*l*.49f,axis,new Color(1,.21f,.013f),strength,8+Noise(k)*.55f,.78f);
                if(j==0)Glow(q,h*.21f,Sun,1.55f*strength);
                float phase=Repeat(now*(.09f+Noise(k)*.027f)+j*.2f,1);
                var mote=centre+h*(Y*phase+radial*.23f*phase+right*(.17f*Sin(t*.45f)));
                Ray(mote,mote+Y*(.121f*h),.019f*h,.002f,Sun,Sin(phase*PI)*strength,0);
            }
        }
    }
}
