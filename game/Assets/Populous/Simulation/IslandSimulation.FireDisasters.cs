using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class FireDisasterCast
    {
        internal const float StormRadius=5.5f;
        internal const float OpeningCore=1.65f, OpeningWave=2.5f, RainCore=.86f, RainWave=2.1f;
        internal bool Dispersed;
        internal readonly int Model, StartTurn;
        internal int ImpactTurn=>StartTurn+Flight.ReleaseTurn;
        internal readonly float X,Z;
        internal readonly LandBridgeFlight Flight;
        internal readonly List<FireMeteor> Meteors = new List<FireMeteor>();
        internal readonly Random Random;
        internal readonly GroundFireSource Fire;
        internal readonly int TargetAltitude;
        internal readonly Dictionary<int,int> LavaArrival = new();
        internal readonly Dictionary<int,int> LavaDue = new();
        internal readonly Dictionary<int,int> LavaBeds = new();
        internal readonly List<(int cell,int turn)> LavaFront = new();
        internal FireDisasterCast(int model,IPlayfield world,SimUnit caster,float x,float z,int turn,int seed)
        {
            Model=model; StartTurn=turn;
            Fire=new GroundFireSource(caster.Tribe);
            X=GridRoutes.Wrap(x,world.Size); Z=GridRoutes.Wrap(z,world.Size);
            Flight=new LandBridgeFlight(world,caster,X,Z,TerrainSurface.SpellAltitude(world,X,Z));

            TargetAltitude=TerrainSurface.SpellAltitude(world,X,Z);
            Random=new Random(seed);
        }
    }

    internal sealed class FireMeteor
    {
        internal readonly float OriginX,OriginZ,StepX,StepZ;
        internal readonly int Start,Altitude,ShotModel,UpwardSpeed;
        internal int Land { get; private set; } = int.MaxValue;
        internal float X { get; private set; }
        internal float Z { get; private set; }

        internal FireMeteor(int shotModel,float x,float z,int altitude,int start,float stepX=0,float stepZ=0,int upwardSpeed=-125)
        {
            ShotModel=shotModel; X=OriginX=x; Z=OriginZ=z; Altitude=altitude; Start=start;
            StepX=stepX; StepZ=stepZ; UpwardSpeed=upwardSpeed;
        }

        internal float HeightAt(float age) => Altitude+age*UpwardSpeed-(ShotModel==4 ? 0 : 16*age*(age-1));

        internal void Advance(IPlayfield world,int turn)
        {
            int age=turn-Start;
            if (Land!=int.MaxValue || age<=0) return;
            X=GridRoutes.Wrap(OriginX+StepX*age,world.Size);
            Z=GridRoutes.Wrap(OriginZ+StepZ*age,world.Size);
            int surface=TerrainSurface.SpellAltitude(world,X,Z);
            if (HeightAt(age)<surface+(ShotModel==4 ? 105 : 0)) Land=turn;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<FireDisasterCast> fireDisasters = new List<FireDisasterCast>();
        private int lastDisasterTurn { get=>Book.Disaster; set=>Book.Disaster=value; }
        internal int FireDisasterCastAge => TickNumber-lastDisasterTurn < CastingTurns ? TickNumber-lastDisasterTurn : -1;
        internal event Action<FireDisasterCast> FireDisasterStarted;
        internal float VolcanoShake(float x,float z)
        {
            float strength=0;
            foreach (var spell in fireDisasters)
            {
                int age=TickNumber-spell.ImpactTurn;
                if (spell.Model!=16 || age<=0 || age>=160) continue;
                float near=Math.Max(0,1-CellDistance(spell.X,spell.Z,x,z)/400);
                strength=Math.Max(strength,near*(float)Math.Sin(Math.Min(age,160-age)*Math.PI/160));
            }
            return strength;
        }
        internal float FireDisasterRange(int model) => CurrentSpellRange(model==16 ? 12 : 16);

        internal CastTarget CheckFireDisaster(int model,float x,float z)
        {
            if ((model!=8 && model!=16) || !IsFourTribeMatch || SkirmishEnded || !Leader.IsAlive || Leader.IsAirborne ||
                Leader.GroundShoved || IsShamanCasting || SpellShots(model)<=Book.Reserved[model] ||
                float.IsNaN(x) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(z)) return CastTarget.Blocked;
            float dx=GridRoutes.Delta(Leader.X,x,world.Size),dz=GridRoutes.Delta(Leader.Z,z,world.Size);
            float range=FireDisasterRange(model);
            return dx*dx+dz*dz<=range*range ? CastTarget.Available : CastTarget.OutOfRange;
        }

        internal bool CastFireDisaster(int model,float x,float z)
        {
            if (CheckFireDisaster(model,x,z)!=CastTarget.Available) return false;
            Book.Reserved[model]++;
            lastDisasterTurn=TickNumber;
            BeginFireDisaster(model,Leader,x,z);
            return true;
        }

        private void BeginFireDisaster(int model,SimUnit caster,float x,float z)
        {
            BeginMobileCast(caster,x,z);
            var cast=new FireDisasterCast(model,world,caster,x,z,TickNumber,
                unchecked(4752 + 71*TickNumber + (int)(x*512) + 31*(int)(z*512)));
            FollowDeck(caster,cast.Flight,cast.X,cast.Z);
            fireDisasters.Add(cast);
            ReportCast(caster,model,x,z);
            FireDisasterStarted?.Invoke(cast);
        }

        private bool AdvanceFireDisasters()
        {
            bool changed=false;
            for (int i=fireDisasters.Count-1;i>=0;i--)
            {
                var cast=fireDisasters[i];
                int age=TickNumber-cast.ImpactTurn;
                if (age<0) continue;
                if (age==0)
                {
                    if (OnShores || cast.Fire.Owner==Tribe.Blue)
                    {
                        DeliverShot(cast.Fire.Owner,cast.Model);
                    }
                    else rivalFirestormShots[(int)cast.Fire.Owner]--;
                }
                if (cast.Model==8 && age<220 && age%4==0) DropStormStone(cast,age/4);
                if (cast.Model==16) changed |= AdvanceVolcano(cast,age);
                foreach (var meteor in cast.Meteors)
                {
                    meteor.Advance(world,TickNumber);
                    if (meteor.Land==int.MaxValue) continue;
                    int blastAge=TickNumber-meteor.Land;
                    if(cast.Model==8)
                    {
                        if(blastAge==0) StormImpact(cast,meteor);
                        if(blastAge==3) FrightenBystanders(meteor.X,meteor.Z,cast.Fire.Owner,cast);
                        continue;
                    }
                    if (blastAge<0 || blastAge>2) continue;
                    if (blastAge==0)
                    {
                        StrikeBuildings(meteor.X,meteor.Z,cast.Fire.Owner);
                        IgniteBuildingAt(meteor.X,meteor.Z,cast.Fire.Owner);
                    }
                    const ExplosionSource source=ExplosionSource.Other;
                    StrikeVehicleWave(meteor.X,meteor.Z,cast.X,cast.Z,blastAge);
                    if (blastAge==2)
                        foreach (var p in wildmen) ApplyExplosionWave(meteor.X,meteor.Z,cast.X,cast.Z,p.Body,blastAge,false,cast.Fire.Owner,source);
                    foreach (var person in enemies) ApplyExplosionWave(meteor.X,meteor.Z,cast.X,cast.Z,person,blastAge,!Allied(person.Tribe,cast.Fire.Owner),cast.Fire.Owner,source);
                    for (int j=-1;j<ActiveBraveCount;j++)
                        ApplyExplosionWave(meteor.X,meteor.Z,cast.X,cast.Z,j<0?Shaman:braves[j],blastAge,!Allied(cast.Fire.Owner,Tribe.Blue),cast.Fire.Owner,source);
                }
                if (age>=240) fireDisasters.RemoveAt(i);
            }
            return changed;
        }

        // Hit the intended centre first. A stratified disc avoids both empty centres
        // and the invisible corner hits of independent X and Z scatter.
        private void DropStormStone(FireDisasterCast storm,int index)
        {
            int angle=(index*782+storm.StartTurn*31+storm.Random.Next(128))&2047;
            int ring=index*7%18;
            int radius=index==0 ? 0 : (int)(512*(FireDisasterCast.StormRadius-.22f)*
                Math.Sqrt((ring+storm.Random.Next(256)/256.0)/18));
            var offset=LandBridgeFlight.OffsetAtAngle(angle,radius);
            float x=GridRoutes.Wrap(storm.X+offset.x/512f,world.Size);
            float z=GridRoutes.Wrap(storm.Z+offset.z/512f,world.Size);
            int altitude=TerrainSurface.SpellAltitude(world,x,z)+(index==0 ? 1180 : 1540);
            storm.Meteors.Add(new FireMeteor(4,x,z,altitude,TickNumber,upwardSpeed:index==0 ? -196 : -144));
        }

        private void StormImpact(FireDisasterCast storm,FireMeteor rock)
        {
            const float extent=FireDisasterCast.StormRadius;
            bool opening=rock==storm.Meteors[0];
            float core=opening ? FireDisasterCast.OpeningCore : FireDisasterCast.RainCore;
            float wave=opening ? FireDisasterCast.OpeningWave : FireDisasterCast.RainWave;
            Tribe owner=storm.Fire.Owner;
            void Hit(SimUnit p)
            {
                if(!p.IsAlive || p.IsInsideHut || p.AngelCarrier!=null || p.IsShielded ||
                    CellDistance(storm.X,storm.Z,p.X,p.Z)>extent*extent)return;
                float d=CellDistance(rock.X,rock.Z,p.X,p.Z);
                if(d>wave*wave)return;
                bool direct=d<=core*core;
                if(p.Boat==null)
                    PushFromExplosion(rock.X,rock.Z,storm.X,storm.Z,p,direct?2:1,owner,ExplosionSource.Firestorm);
                if(Allied(p.Tribe,owner))return;
                ApplyBlow(p,direct ? p.Life : (int)(115+270*(1-d/(wave*wave))),owner);
                if(p.IsAlive && !p.IsAirborne && !p.IsDrowning && p.Boat==null)
                    BeginPanic(p,rock.X,rock.Z);
            }
            Hit(Shaman);
            foreach(var p in braves)Hit(p);
            foreach(var p in enemies)Hit(p);
            foreach(var p in wildmen)Hit(p.Body);
            StrikeVehicleWave(rock.X,rock.Z,storm.X,storm.Z,0,storm);
            StrikeBuildings(rock.X,rock.Z,owner,storm:storm);
            IgniteBuildingAt(rock.X,rock.Z,owner);
        }

        private bool AdvanceVolcano(FireDisasterCast cast, int age)
        {
            bool changed=false;
            int phase=age-80;
            int cx=GridRoutes.Nearest(cast.X,world.Size),cz=GridRoutes.Nearest(cast.Z,world.Size);
            if (phase>=1 && phase<60)
            {
                // The crater sinks while its rim rises. At 30 turns the central lava plug starts up.
                for (int dz=-4;dz<=4;dz++)
                for (int dx=-4;dx<=4;dx++)
                {
                    int raw=(int)Math.Sqrt((dx*dx+dz*dz)*512.0*512);
                    if (raw>=2560) continue;
                    int ix=GridRoutes.Wrap(cx+dx,world.Size),iz=GridRoutes.Wrap(cz+dz,world.Size);
                    int old=world.GetHeight(ix,iz);
                    int target=raw>=1280 ? Math.Max(old,(2560-raw)*1024/1280) :
                        raw<640 ? 1 : (int)(1024*Math.Cos((1280-raw)*Math.PI/1280));
                    int value=old+(target-old)/(60-phase);
                    if (phase>=30 && Math.Abs(dx)<=1 && Math.Abs(dz)<=1)
                        value=Math.Max(value,(phase-30)*944/30);
                    if (value!=old)
                    {
                        world.SetHeight(ix,iz,value);
                        disturbedVertices.Add(iz*world.Size+ix);
                        changed=true;
                    }
                }
            }
            if (phase>=35 && phase<60) EjectLava(cast);
            if (phase>=30 && phase<=133) changed |= AdvanceLavaFlow(cast,cx,cz,phase);
            if (phase>=30 && phase<=133)
            {
                for (int i=woodSources.Count-1;i>=0;i--)
                {
                    var wood=woodSources[i];
                    if (cast.LavaArrival.ContainsKey(wood.Z*world.Size+wood.X)) IgniteTimber(wood,1);
                }
                foreach (var unit in enemies) BurnOnVolcano(cast,unit);
                foreach (var p in wildmen) BurnOnVolcano(cast,p.Body);
                for (int j=-1;j<ActiveBraveCount;j++) BurnOnVolcano(cast,j<0?Shaman:braves[j]);
            }
            if (phase==30) CollapseCraterBuildings(cx,cz);
            return changed;
        }

        private void CollapseCraterBuildings(int cx,int cz)
        {
            // At the first lava flow the Volcano removes the physical buildings in
            // its six-by-six square, even on a flat foundation and for its own tribe.
            foreach (var site in raisedBuildings)
            {
                if (site.Destroyed || site.CollapseTurn>=0 || site.IsPrison || site.Settlement?.IsGuardPost==true) continue;
                var cell=site.EntityCell(world.Size);
                float dx=GridRoutes.Delta(cx,cell.x,world.Size),dz=GridRoutes.Delta(cz,cell.z,world.Size);
                if (dx< -3 || dx>2 || dz< -3 || dz>2) continue;
                site.MarkCollapse(TickNumber);
                if (!settlingFoundations.Contains(site)) settlingFoundations.Add(site);
                ReleaseRoofOccupants(site.Settlement);
            }
        }

        private void EjectLava(FireDisasterCast cast)
        {
            int roll=cast.Random.Next(8);
            int count=roll<2 ? cast.Random.Next(8) : roll<4 ? 1 : 0;
            int model=roll<2 ? 7 : 8;
            double angle=cast.Random.NextDouble()*2*Math.PI;
            float radius=2*cast.Random.Next(128)/512f;
            float x=GridRoutes.Wrap(cast.X+radius*(float)Math.Sin(angle),world.Size);
            float z=GridRoutes.Wrap(cast.Z+radius*(float)Math.Cos(angle),world.Size);
            for (int i=0;i<count;i++)
            {
                double direction=cast.Random.NextDouble()*2*Math.PI;
                int speed=100+cast.Random.Next(128), lift=225+cast.Random.Next(128);
                float vx=(int)(speed*Math.Sin(direction))/512f, vz=(int)(speed*Math.Cos(direction))/512f;
                cast.Meteors.Add(new FireMeteor(model,x,z,cast.TargetAltitude+(model==8?100:0),TickNumber,vx,vz,lift));
            }
        }

        private bool AdvanceLavaFlow(FireDisasterCast cast,int cx,int cz,int phase)
        {
            int size=world.Size;
            void Schedule(int x,int z,int when)
            {
                int cell=z*size+x;
                if (cast.LavaArrival.ContainsKey(cell)) return;
                if (cast.LavaDue.TryGetValue(cell,out int previous) && previous<=when) return;
                cast.LavaDue[cell]=when;
                cast.LavaFront.Add((cell,when));
            }
            if (phase==30)
            {
                for (int z=-1;z<=1;z++)
                    for (int x=-1;x<=1;x++)
                        Schedule(GridRoutes.Wrap(cx+x,size),GridRoutes.Wrap(cz+z,size),TickNumber);
            }

            for (int i=cast.LavaFront.Count-1;i>=0;i--)
            {
                var front=cast.LavaFront[i];
                if (front.turn>TickNumber) continue;
                cast.LavaFront.RemoveAt(i);
                if (!cast.LavaDue.Remove(front.cell) || cast.LavaArrival.ContainsKey(front.cell)) continue;
                cast.LavaArrival.Add(front.cell,TickNumber);
                DamageLand(front.cell,TickNumber+4,cast.ImpactTurn+224,cast.ImpactTurn+213);
            }
            // The nine central squares fill before the lava spills over the crater rim.
            bool changed=false;
            foreach (var entry in cast.LavaArrival)
            {
                int cell=entry.Key,x=cell%size,z=cell/size;
                int height=world.GetHeight(x,z);
                float distance=CellDistance(cx,cz,x,z);
                if (phase>=60 && height>world.WaterHeight)
                {
                    if (!cast.LavaBeds.TryGetValue(cell,out int bed)) cast.LavaBeds[cell]=bed=height;
                    int gain=distance<=2 ? (phase%8==0 ? 0 : 1) : 2;
                    int next=Math.Min(Math.Min(1024,bed+64),height+gain);
                    if (next>height)
                    {
                        world.SetHeight(x,z,next);
                        disturbedVertices.Add(cell);
                        changed=true;
                    }
                }
                int spreadTurn=Math.Max(cast.ImpactTurn+133,entry.Value);
                bool risingCore=distance<=2 && phase>=54 && phase<=76;
                if (TickNumber!=spreadTurn && !risingCore) continue;
                if (distance>=169 || (height<=world.WaterHeight && distance>25)) continue;
                for (int dz=-1;dz<=1;dz++)
                    for (int dx=-1;dx<=1;dx++)
                    {
                        if (dx==0 && dz==0) continue;
                        int nx=GridRoutes.Wrap(x+dx,size),nz=GridRoutes.Wrap(z+dz,size);
                        int drop=height-world.GetHeight(nx,nz);
                        if (drop < -40) continue;
                        // A level cell takes about eight turns to cross, versus four
                        // down a steep bank. Below the rim the broad front floods
                        // neighbouring diagonal and axial cells together.
                        int delay=(drop>64 ? 4 : 8)+(distance<=16 && dx!=0 && dz!=0 ? 4 : 0);
                        Schedule(nx,nz,TickNumber+delay+((nx*31+nz*17)&1));
                    }
            }
            return changed;
        }

        private void BurnOnVolcano(FireDisasterCast cast,SimUnit unit)
        {
            if (!unit.IsAlive || (unit.IsAirborne && !unit.FallingWithGround) || unit.IsInsideHut || unit.Boat!=null) return;
            int x=GridRoutes.Nearest(unit.X,world.Size),z=GridRoutes.Nearest(unit.Z,world.Size);
            // In the original, a fresh Brave walking into the centre still burns a hundred
            // turns after the lava first arrives. The whole flow then becomes safe together.
            if (cast.LavaArrival.ContainsKey(z*world.Size+x))
                IgnitePerson(unit,cast.Fire);
        }
    }

}
