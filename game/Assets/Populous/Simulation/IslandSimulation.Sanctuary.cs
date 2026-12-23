using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal const float RebirthRadius=3.85f;
        private List<(int x,int z,int height)>[] sanctuary;

        // Remember the actual starting ground. Sampling the modified heights at
        // death let a Volcano permanently lift a circle, or erosion drown it.
        private void RememberCircles()
        {
            sanctuary=new List<(int,int,int)>[TribeSlots];
            for(int i=0;i<TribeSlots;i++)
            {
                var home=tribalHomes[i];
                if(!ActiveTribe((Tribe)i) || i!=0 && !enemies.Exists(p=>(int)p.Tribe==i &&
                    p.Role==UnitRole.Shaman && !p.IsGhost))continue;
                var ground=sanctuary[i]=new List<(int,int,int)>();
                int cx=GridRoutes.Nearest(home.x,world.Size),cz=GridRoutes.Nearest(home.z,world.Size);
                for(int z=-4;z<=5;z++)
                for(int x=-4;x<=5;x++)
                {
                    if((x-.5f)*(x-.5f)+(z-.5f)*(z-.5f)>19)continue;
                    int ix=GridRoutes.Wrap(cx+x,world.Size),iz=GridRoutes.Wrap(cz+z,world.Size);
                    int height=world.GetHeight(ix,iz);
                    if((x is 0 or 1) && (z is 0 or 1))height=Math.Max(height,world.WaterHeight+64);
                    ground.Add((ix,iz,height));
                }
            }
        }

        private bool RestoreCircle(int i)
        {
            if(sanctuary?[i]==null)return false;
            bool changed=false;
            foreach(var v in sanctuary[i])
            {
                scorchedGround.Remove(v.z*world.Size+v.x);
                if(world.GetHeight(v.x,v.z)==v.height)continue;
                world.SetHeight(v.x,v.z,v.height);
                changed=true;
            }
            return changed;
        }

        private void AdvanceSanctuaries()
        {
            if(TickNumber==1 || TickNumber==25 || sanctuary==null)RememberCircles();
            for(int i=0;i<TribeSlots;i++)
            {
                if(sanctuary[i]==null || TribeDefeated((Tribe)i))continue;
                int age=TickNumber-groundReturnTurns[i];
                bool opening=OnShores && TickNumber==OpeningCircleTurn;
                if(!opening && (groundReturnTurns[i]<0 || age<0 || age>8))continue;
                PurifyCircle((Tribe)i,opening || age==0);
            }
        }

        // Resolve the shock front before a new Shaman enters the world. A brief
        // afterglow extinguishes persistent hazards but only the initial blast
        // can kill an intruder. Allies keep their orders and their buildings.
        private void PurifyCircle(Tribe owner,bool strike)
        {
            var home=tribalHomes[(int)owner];
            bool Inside(float x,float z,float radius=RebirthRadius) =>
                CellDistance(home.x,home.z,x,z)<=radius*radius;
            foreach(var gust in hazards)
                if(Inside(gust.X,gust.Z,gust.Cast.Model==11 ? RebirthRadius+1.5f : RebirthRadius))
                    gust.Finished=true;
            for(int k=swarms.Count-1;k>=0;k--)
            {
                var swarm=swarms[k];
                if(swarm.ImpactTurn>=TickNumber || !Inside(swarm.X,swarm.Z,RebirthRadius+1))continue;
                swarm.Dispersed=true;
                swarms.RemoveAt(k);
            }
            for(int k=fireDisasters.Count-1;k>=0;k--)
            {
                var storm=fireDisasters[k];
                if(storm.ImpactTurn>=TickNumber || !Inside(storm.X,storm.Z))continue;
                storm.Dispersed=true;
                fireDisasters.RemoveAt(k);
            }
            for(int k=groundSpells.Count-1;k>=0;k--)
            {
                var spell=groundSpells[k];
                if(spell.ImpactTurn>=TickNumber || !Inside(spell.X,spell.Z))continue;
                spell.Dispersed=true;
                groundSpells.RemoveAt(k);
            }
            void Sweep(SimUnit p)
            {
                if(p.Whirlwind?.Finished==true)
                {
                    p.Whirlwind=null;
                    p.ClearAirMotion();
                }
                if(!p.IsAlive || !Inside(p.X,p.Z))return;
                if(!Allied(p.Tribe,owner))
                {
                    if(strike) DamagePerson(p,p.Life,attacker:owner);
                    return;
                }
                p.LastFootAltitude=-1;
                p.PanicUntil=0;
                p.GroundFire=null;
                p.GroundBurnUntil=-1;
                if(p.IsDrowning)
                {
                    p.DrownStart=-1;
                    p.DrowningAttacker=null;
                }
            }
            Sweep(Shaman);
            foreach(var p in braves)Sweep(p);
            foreach(var p in enemies)Sweep(p);
            foreach(var p in wildmen)
                if(p.Body.Whirlwind?.Finished==true)
                {
                    p.Body.Whirlwind=null;
                    p.Body.ClearAirMotion();
                }
        }
    }
}
