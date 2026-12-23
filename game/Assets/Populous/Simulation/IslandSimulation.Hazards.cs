using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class SpellHazard
    {
        internal readonly FollowerSpellCast Cast;
        internal readonly Random Random,TimberRandom;
        internal float X,Z,PreviousX,PreviousZ;
        internal int TravelAngle,TravelTurns;
        internal readonly WindFunnel Funnel;
        private readonly (float x,float z)[] wake;
        private int lastWindAge;
        internal (float x,float z) WindAt(int turn) =>
            wake[Math.Max(0,Math.Min(lastWindAge,turn-Cast.ImpactTurn))&63];
        internal readonly int ReedLayout, ReedSprite, SwampFirstScan;
        internal int Remaining=10;
        internal bool Finished, RemovalOrdered;

        internal SpellHazard(FollowerSpellCast cast)
        {
            Cast=cast;
            X=PreviousX=cast.X; Z=PreviousZ=cast.Z;
            int seed=unchecked(cast.StartTurn*1381+(int)cast.X*71+(int)cast.Z*373+(int)cast.Owner*79);
            Random=new Random(seed);
            TimberRandom=new Random(seed^0x54494d42);
            if (cast.Model==11)
            {
                SwampFirstScan=1+(seed & 3);
                // Visual choices are stable across camera movement, replay and save restoration.
                ReedLayout=Random.Next(10);
                ReedSprite=Random.Next(12);
            }
            if(cast.Model==4)
            {
                Funnel=new WindFunnel(seed^0x46554e4c);
                // Short visual history for fragments leaving the funnel.
                // Replaying a turn yields the same trajectory at any frame rate.
                wake=new (float,float)[64];
                wake[0]=(X,Z);
                TravelAngle=Random.Next(2048);
                TravelTurns=Random.Next(8);
            }
        }

        internal void MoveWind(int age,int size)
        {
            PreviousX=X;
            PreviousZ=Z;
            var step=LandBridgeFlight.OffsetAtAngle(TravelAngle,120);
            X=GridRoutes.Wrap(X+step.x/512f,size);
            Z=GridRoutes.Wrap(Z+step.z/512f,size);
            lastWindAge=age;
            wake[age&63]=(X,Z);
            if(--TravelTurns>0) return;

            bool returning=age<100;
            var launch=Cast.Flight.LaunchPoint;
            float dx=returning ? GridRoutes.Delta(X,Cast.X,size) : GridRoutes.Delta(launch.x,X,size);
            float dz=returning ? GridRoutes.Delta(Z,Cast.Z,size) : GridRoutes.Delta(launch.z,Z,size);
            int bearing=LandBridgeFlight.Heading((int)Math.Round(dx*512),(int)Math.Round(dz*512));
            int spread=returning ? 227 : 426;
            TravelAngle=(bearing+Random.Next(-spread,spread+1))&2047;
            TravelTurns=Random.Next(returning ? 8 : 32);
        }
    }

    public sealed partial class SimUnit
    {
        internal SpellHazard Whirlwind;
        internal int WindRelease, SwampDeath=-1;
        internal int SwampDraw(int turn)
        {
            if (SwampDeath<0 || !IsDying) return -1;
            bool shaman=Role==UnitRole.Shaman;
            return turn-SwampDeath<5 ? (shaman ? 680 : 304) : (shaman ? 352 : 312);
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<SpellHazard> hazards=new List<SpellHazard>();
        internal IReadOnlyList<SpellHazard> Hazards=>hazards;
        private readonly List<SpellHazard> fadingWinds=new();
        internal SpellHazard HazardForView(FollowerSpellCast cast)
        {
            foreach(var hazard in hazards) if(hazard.Cast==cast) return hazard;
            foreach(var wind in fadingWinds) if(wind.Cast==cast) return wind;
            return null;
        }
        internal event Action<FollowerSpellCast> HazardStarted;
        internal float HazardRange=>CurrentSpellRange(16);
        internal int HazardCastAgeFor(Tribe tribe)=>lastFollowerModel[(int)tribe] is 4 or 11 ? FollowerCastAge(tribe) : -1;
        internal int HazardCastAge=>HazardCastAgeFor(Commander);
        internal CastTarget CheckHazardTarget(int model,float x,float z)=>model is 4 or 11 ? CheckFollowerSpellTarget(model,Leader,x,z) : CastTarget.Blocked;
        internal bool CastHazard(int model,float x,float z)=>CastHazard(model,Commander,x,z);
        internal bool CastHazard(int model,Tribe tribe,float x,float z)=>model is 4 or 11 && CastFollowerSpell(model,tribe,x,z);

        private void StartHazard(FollowerSpellCast cast)
        {
            if (cast.Model==11)
            {
                int count=0;
                SpellHazard oldest=null;
                foreach(var h in hazards)
                    if (!h.Finished && h.Cast.Owner==cast.Owner && h.Cast.Model==11) { count++; oldest??=h; }
                if (count>=30) oldest.Finished=true;
            }
            hazards.Add(new SpellHazard(cast));
        }

        private bool OrderRemoveSwamp(int halfX,int halfZ)
        {
            int span=world.Size*2;
            if ((uint)halfX>=(uint)span || (uint)halfZ>=(uint)span) return false;
            // The first Swamp placed wins when two owned patches overlap.
            foreach (var patch in hazards)
            {
                if (patch.Cast.Model!=11 || patch.Cast.Owner!=Commander || patch.Finished) continue;
                int x=2*GridRoutes.Nearest(patch.X,world.Size);
                int z=2*GridRoutes.Nearest(patch.Z,world.Size);
                if (Math.Abs(GridRoutes.Delta(x,halfX,span))>3 || Math.Abs(GridRoutes.Delta(z,halfZ,span))>3) continue;
                patch.RemovalOrdered=true;
                return true;
            }
            return false;
        }

        private void AdvanceHazards()
        {
            for(int i=fadingWinds.Count-1;i>=0;i--)
                if(TickNumber-fadingWinds[i].Cast.ImpactTurn>=WindFunnel.DustEndAge) fadingWinds.RemoveAt(i);
            AdvanceWindTimber();
            for(int i=hazards.Count-1;i>=0;i--)
            {
                var hazard=hazards[i];
                int age=TickNumber-hazard.Cast.ImpactTurn;
                bool swamp=hazard.Cast.Model==11;
                if (hazard.RemovalOrdered || age>=(swamp ? 32000 : 224)) hazard.Finished=true;
                if (swamp && !hazard.Finished && (age<hazard.SwampFirstScan || (age-hazard.SwampFirstScan)%4!=0))
                    continue;
                if (!swamp && age>=1 && age<=4)
                {
                    var launch=hazard.Cast.Flight.LaunchPoint;
                    float sx=launch.x,sz=launch.z;
                    if (age<=3) StrikeVehicleWave(hazard.Cast.X,hazard.Cast.Z,sx,sz,age-1);
                    if (age>=2) StrikeVehicleWave(hazard.Cast.X,hazard.Cast.Z,sx,sz,age-2);
                }
                if (!hazard.Finished && !swamp && age>0)
                {
                    hazard.MoveWind(age,world.Size);
                    if (age<200) TakeWindTimber(hazard);
                    if (age<=200) DamageWindBuilding(hazard);
                }
                if (!swamp && !hazard.Finished) hazard.Funnel.Advance(world,hazard,age);
                void Visit(SimUnit unit)
                {
                    if (unit.Whirlwind==hazard)
                    {
                        if (unit.IsAlive) CarryInWind(hazard,unit);
                        else unit.Whirlwind=null;
                        return;
                    }
                    if (hazard.Finished || !unit.IsAlive || unit.IsInsideHut && (swamp || !unit.InGuardTower) ||
                        swamp && unit.Boat!=null || unit.IsAirborne && (swamp || unit.LightningDraw>=0) ||
                        unit.Whirlwind!=null || unit.AngelCarrier!=null || age<1) return;
                    if (swamp)
                    {
                        float dx=GridRoutes.Delta(GridRoutes.Nearest(hazard.X,world.Size),GridRoutes.Nearest(unit.X,world.Size),world.Size);
                        float dz=GridRoutes.Delta(GridRoutes.Nearest(hazard.Z,world.Size),GridRoutes.Nearest(unit.Z,world.Size),world.Size);
                        if (Math.Abs(dx)>1 || Math.Abs(dz)>1) return;
                        DamagePerson(unit,unit.Life,467,hazard.Cast.Owner);
                        unit.SwampDeath=TickNumber;
                        if (--hazard.Remaining==0) hazard.Finished=true;
                        return;
                    }
                    if (age>200 || unit.IsShielded ||
                        GridRoutes.Nearest(hazard.X,world.Size)!=GridRoutes.Nearest(unit.X,world.Size) ||
                        GridRoutes.Nearest(hazard.Z,world.Size)!=GridRoutes.Nearest(unit.Z,world.Size)) return;
                    int floor=TerrainSurface.SpellAltitude(world,unit.X,unit.Z);
                    float altitude=Math.Max(floor+unit.AirHeight,TerrainSurface.CasterAltitude(world,unit));
                    LeaveStruckVehicle(unit);
                    ClearCurrentOrder(unit); unit.Stop(); unit.ClearAirMotion();
                    unit.AirHeight=Math.Max(0,altitude-TerrainSurface.SpellAltitude(world,unit.X,unit.Z));
                    InterruptMeleePush(unit); blastThrows.RemoveAll(p=>p.Unit==unit);
                    unit.Whirlwind=hazard;
                    int firstPhase=1+hazard.Random.Next(8);
                    unit.WindRelease=TickNumber+19-firstPhase;
                    unit.IsAirborne=true;unit.AirDraw=unit.Role==UnitRole.Shaman ? 488 : 152;
                    CarryInWind(hazard,unit);
                }
                Visit(Shaman);
                foreach(var p in braves) Visit(p);
                foreach(var p in enemies) Visit(p);
                foreach(var p in wildmen) Visit(p.Body);
                if (swamp && !hazard.Finished && !SwampGroundLasts(hazard.X,hazard.Z)) hazard.Finished=true;
                if (hazard.Finished)
                {
                    if(!swamp) fadingWinds.Add(hazard);
                    hazards.RemoveAt(i);
                }
            }
            // A passing funnel can catch an ejected person before their next free-flight step.
            AdvanceBlastBodies(windEjections:true);
        }

        private bool SwampGroundLasts(float x,float z)
        {
            int cx=GridRoutes.Nearest(x,world.Size),cz=GridRoutes.Nearest(z,world.Size);
            int shoreOrLand=0;
            for (int dz=-1;dz<=1;dz++)
                for (int dx=-1;dx<=1;dx++)
                    if (!TerrainSurface.OpenSeaCell(world,cx+dx,cz+dz)) shoreOrLand++;
            return shoreOrLand>=5;
        }

        // Raw horizontal offsets of a carried person at native substates 1 through 18.
        private static readonly (int x,int z)[] WindOrbit={
            (7,10),(-11,23),(-40,6),(-37,-39),(15,-65),(75,-27),(73,56),(-8,106),(-105,58),
            (-119,-63),(-14,-147),(124,-100),(165,54),(48,180),(-134,150),(-212,-32),(-96,-207),(127,-205)
        };

        private void CarryInWind(SpellHazard hazard,SimUnit unit)
        {
            int altitude=TerrainSurface.SpellAltitude(world,unit.X,unit.Z)+(int)unit.AirHeight;
            if (TickNumber>=unit.WindRelease || TickNumber-hazard.Cast.ImpactTurn>=200)
            {
                var impulse=LandBridgeFlight.OffsetAtAngle(hazard.Random.Next(2048),204);
                unit.Whirlwind=null;
                blastThrows.Add(new BlastThrow{Unit=unit,Attacker=hazard.Cast.Owner,LaunchTurn=TickNumber,PulseTurn=-1,
                    Altitude=altitude,SpeedX=impulse.x,SpeedZ=impulse.z,SpeedY=230,WindEjection=true});
                return;
            }
            int phase=19-(unit.WindRelease-TickNumber);
            var orbit=WindOrbit[phase-1];
            unit.X=GridRoutes.Wrap(hazard.X+orbit.x/512f,world.Size);
            unit.Z=GridRoutes.Wrap(hazard.Z+orbit.z/512f,world.Size);
            int lift=(phase*1440+18)/19-38+hazard.Random.Next(76);
            int funnelGround=TerrainSurface.SpellAltitude(world,hazard.X,hazard.Z);
            int ground=TerrainSurface.SpellAltitude(world,unit.X,unit.Z);
            unit.AirHeight=Math.Max(0,Math.Max(altitude,funnelGround+lift)-ground);
        }
    }
}
