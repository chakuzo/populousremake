using System;
using System.Collections.Generic;
using System.Linq;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal bool IsGhost;
        internal int GhostBornTurn=-1;
        internal SummonedAngel AngelCarrier, SkyTarget;
        internal int ScorchedAt=-1;
    }

    internal sealed class SummonedAngel
    {
        internal readonly Tribe Tribe;
        internal readonly int Born;
        internal float X,Z,PreviousX,PreviousZ,Altitude,PreviousAltitude,HeadingX,HeadingZ;
        internal const int MaxLife=10000, MaxCaptures=8;
        internal bool Departing;
        internal int Id=>Born*ShoreRules.Seats+(int)Tribe;
        internal int Facing,PreviousFacing,TravelAngle;
        internal readonly DragonBreath Fire=new DragonBreath();
        internal readonly AngelHunt Hunt=new AngelHunt();
        internal SimUnit Target,LastGunner;
        internal SummonedAngel Rival;
        internal int Life=MaxLife,HitTurn=-100,GunnerTurn=-100,BiteTurn=-100;
        internal int CapturedAt=-1,Kills,DiedAt=-1;
        internal bool Alive=>DiedAt<0;
        internal SummonedAngel(FollowerSpellCast cast,float terrain,double heading)
        {
            Tribe=cast.Owner; Born=cast.PulseTurn;
            Hunt.Since=Born;
            X=PreviousX=cast.X; Z=PreviousZ=cast.Z; Altitude=PreviousAltitude=terrain;
            HeadingX=(float)Math.Sin(heading); HeadingZ=(float)Math.Cos(heading);
            Facing=PreviousFacing=TravelAngle=(int)Math.Round(heading*1024/Math.PI)&2047;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<SimUnit> ghosts=new List<SimUnit>();
        private readonly List<SummonedAngel> angels=new List<SummonedAngel>();
        private readonly Random spiritRandom=new Random(4752);
        internal IReadOnlyList<SummonedAngel> Angels=>angels;
        internal event Action<FollowerSpellCast> SummonStarted;
        internal event Action<SummonedAngel> AngelAppeared;
        internal int SummonCastAgeFor(Tribe tribe) => lastFollowerModel[(int)tribe] is 9 or 13 ? FollowerCastAge(tribe) : -1;
        internal int SummonCastAge=>SummonCastAgeFor(Commander);
        internal float SummonRange(int model)=>CurrentSpellRange(model==13 ? 12 : 16);
        internal CastTarget CheckSummonTarget(int model,float x,float z)=>model is 9 or 13 ? CheckFollowerSpellTarget(model,Leader,x,z) : CastTarget.Blocked;
        internal bool CastSummon(int model,float x,float z)=>CastSummon(model,Commander,x,z);
        internal bool CastSummon(int model,Tribe tribe,float x,float z)=>model is 9 or 13 && CastFollowerSpell(model,tribe,x,z);

        private void ApplySummon(FollowerSpellCast spell)
        {
            if (OnShores && TribeDefeated(spell.Owner))return;
            if (spell.Model==13)
            {
                double heading = spiritRandom.Next(2048) * Math.PI / 1024;
                var angel=new SummonedAngel(spell,TerrainSurface.SpellAltitude(world,spell.X,spell.Z),heading);
                angels.Add(angel); AngelAppeared?.Invoke(angel);
                return;
            }
            UnitRole role=UnitRole.Brave;
            int rank=1;
            int px=GridRoutes.Nearest(spell.X,world.Size), pz=GridRoutes.Nearest(spell.Z,world.Size);
            void Consider(SimUnit person)
            {
                if (!person.IsAlive || person.IsGhost || person.IsInsideHut || person.Tribe!=spell.Owner) return;
                int x=GridRoutes.Nearest(person.X,world.Size), z=GridRoutes.Nearest(person.Z,world.Size);
                if (Math.Abs(GridRoutes.Delta(px,x,world.Size))>1 || Math.Abs(GridRoutes.Delta(pz,z,world.Size))>1) return;
                int priority=person.Role switch { UnitRole.Shaman=>6, UnitRole.Firewarrior=>5, UnitRole.Preacher=>4, UnitRole.Spy=>3, UnitRole.Warrior=>2, _=>1 };
                if (priority>rank) { rank=priority; role=person.Role; }
            }
            Consider(Shaman);
            foreach (var person in braves) Consider(person);
            foreach (var person in enemies) Consider(person);
            int count=role==UnitRole.Brave ? 6 : role==UnitRole.Shaman ? 1 : 3;
            MakeRoomForGhosts(spell.Owner,px,pz,count);
            for (int i=0; i<count; i++)
            {
                float x=GridRoutes.Wrap(spell.X+(float)(spiritRandom.NextDouble()-.5),world.Size);
                float z=GridRoutes.Wrap(spell.Z+(float)(spiritRandom.NextDouble()-.5),world.Size);
                var copy=new SimUnit(role,x,z,world.Size,spell.Owner){IsGhost=true,GhostBornTurn=TickNumber};
                int life=copy.NominalLife;
                copy.SetLife(spiritRandom.Next(life*3/4,life));
                ghosts.Add(copy); AddSettlementPerson(copy);
                copy.ArrivalCell=GridRoutes.Nearest(z,world.Size)*world.Size+GridRoutes.Nearest(x,world.Size);
            }
        }

        private void MakeRoomForGhosts(Tribe owner,int x,int z,int arriving)
        {
            var tribeGhosts=ghosts.Where(p=>p.IsAlive && p.Tribe==owner);
            int excess=tribeGhosts.Count()+arriving-60;
            if (excess<=0) return;

            int size=world.Size;
            int DistanceSquared(SimUnit p)
            {
                int dx=(int)GridRoutes.Delta(x,GridRoutes.Nearest(p.X,size),size);
                int dz=(int)GridRoutes.Delta(z,GridRoutes.Nearest(p.Z,size),size);
                return dx*dx+dz*dz;
            }

            // EE searches the tribe's existing images before it creates any new ones.
            // Images in the target cell are exempt, even if the tribe exceeds sixty.
            var retiring=tribeGhosts.Select(p=>(person:p,distance:DistanceSquared(p)))
                .Where(item=>item.distance>0).OrderByDescending(item=>item.distance).Take(excess).ToArray();
            foreach (var item in retiring) DamagePerson(item.person,item.person.Life,0);
        }

        private void AdvanceSummons()
        {
            for(int i=ghosts.Count-1;i>=0;i--)
            {
                var ghost=ghosts[i];
                if (!ghost.IsAlive) ghosts.RemoveAt(i);
            }
            for(int i=angels.Count-1;i>=0;i--)
            {
                var angel=angels[i];
                if (angel.Alive) AdvanceAngel(angel);
                else if (TickNumber>angel.DiedAt+24) angels.RemoveAt(i);
            }
        }

        private void AdvanceAngel(SummonedAngel angel)
        {
            int age=TickNumber-angel.Born;
            angel.PreviousFacing=angel.Facing;
            angel.PreviousX=angel.X; angel.PreviousZ=angel.Z; angel.PreviousAltitude=angel.Altitude;
            // A totem can be secured long before the first school opens.
            // Bound the hunt without weakening each strike or its counters.
            angel.Departing=angel.Life>0 && (angel.Kills>=SummonedAngel.MaxCaptures || age>=2500);
            if (angel.Departing || angel.Life<=0 || OnShores && TribeDefeated(angel.Tribe))
            {
                FellAngel(angel);
                return;
            }
            AdvanceAngelHunt(angel,age);
            angel.Fire.Advance(angel,TickNumber);
        }

        private void DamageAngel(SummonedAngel angel,int amount,SimUnit gunner=null)
        {
            if (!angel.Alive) return;
            angel.HitTurn=TickNumber;
            angel.Life=Math.Max(0,angel.Life-amount);
            if (gunner!=null && (angel.LastGunner==null || !AngelCanHunt(angel,angel.LastGunner) ||
                TickNumber-angel.GunnerTurn>40))
            {
                angel.LastGunner=gunner;
                angel.GunnerTurn=TickNumber;
            }
            if (angel.Life==0) FellAngel(angel);
        }

        private void FellAngel(SummonedAngel angel)
        {
            if (angel.CapturedAt>=0) ReleaseAngelVictim(angel,false);
            angel.DiedAt=TickNumber;
            angel.Life=0;
            if (angel.Rival?.Rival==angel) angel.Rival.Rival=null;
            angel.Target=null;
            angel.Rival=null;
        }

        private void TakeAngelVictim(SummonedAngel angel)
        {
            var victim=angel.Target;
            bool indoor=victim.IsInsideHut;
            // Free the dwelling, training queue or tower seat exactly once.
            // The normal exit relocates a resident to the door. Here the
            // creature draws them up through the roof instead.
            ClearCurrentOrder(victim);
            victim.Stop();
            victim.ClearAirMotion();
            blastThrows.RemoveAll(body=>body.Unit==victim);
            InterruptMeleePush(victim);
            victim.AngelCarrier=angel;
            victim.IsAirborne=true;
            victim.AirDraw=victim.Role==UnitRole.Shaman ? 488 : 152;
            angel.CapturedAt=TickNumber;
            angel.Hunt.RoofPickup=indoor;
            angel.Hunt.LiftAltitude=angel.Altitude;
            angel.Hunt.Begin(AngelHunt.Phase.Lift,TickNumber);
            CarryInJaws(angel,0);
            FrightenBystanders(victim.X,victim.Z,angel.Tribe);
        }

        private void CarryInJaws(SummonedAngel angel,int age)
        {
            var p=angel.Target;
            var jaw=LandBridgeFlight.OffsetAtAngle(angel.Facing,448);
            p.X=GridRoutes.Wrap(angel.X+jaw.x/512f,world.Size);
            p.Z=GridRoutes.Wrap(angel.Z+jaw.z/512f,world.Size);
            float gap=age<16 ? 83 : Math.Max(25,83-(age-16)*10);
            p.AirHeight=Math.Max(0,angel.Altitude-gap-TerrainSurface.SpellAltitude(world,p.X,p.Z));
            p.FacingX=-angel.HeadingX; p.FacingZ=-angel.HeadingZ;
        }

        private void ReleaseAngelVictim(SummonedAngel angel,bool burning)
        {
            var victim=angel.Target;
            if (victim!=null && victim.AngelCarrier==angel)
            {
                victim.AngelCarrier=null;
                if (victim.IsAlive)
                {
                    // Use the same gravity and terrain collision as other airborne
                    // bodies. Destroying a carrier early gives the captive a chance.
                    int raw=(int)Math.Round(victim.AirHeight)+TerrainSurface.SpellAltitude(world,victim.X,victim.Z);
                    var forward=LandBridgeFlight.OffsetAtAngle(angel.Facing,burning ? 216 : 45);
                    if (burning) victim.ScorchedAt=TickNumber;
                    blastThrows.Add(new BlastThrow {
                        Unit=victim,Attacker=angel.Tribe,Altitude=raw,LaunchTurn=TickNumber,
                        PulseTurn=-1,SpeedX=forward.x,SpeedY=burning ? 121 : 0,SpeedZ=forward.z,
                        DragonFlame=burning
                    });
                }
            }
            angel.Target=null;
            angel.CapturedAt=-1;
        }

        internal SummonedAngel SkyAt(Tribe viewer,float x,float z,float tolerance)
        {
            SummonedAngel picked=null;
            float distance=tolerance*tolerance;
            foreach (var dragon in angels)
            {
                if (!dragon.Alive || Allied(dragon.Tribe,viewer)) continue;
                float d=CellDistance(x,z,dragon.X,dragon.Z);
                if (d>distance) continue;
                picked=dragon;
                distance=d;
            }
            return picked;
        }
    }
}
