using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal int ConversionFlashTurn = -1;
    }

    internal sealed class WildPerson
    {
        internal readonly SimUnit Body;
        internal float X {get => Body.X; set => Body.X=value;}
        internal float Z {get => Body.Z; set => Body.Z=value;}
        internal float FacingX {get => Body.FacingX; set => Body.FacingX=value;}
        internal float FacingZ {get => Body.FacingZ; set => Body.FacingZ=value;}
        internal float PreviousX, PreviousZ;
        internal int ChangesAt, FrameOffset, Draw = 8, Hunger, Thirst, NextChoice, ObserveAgain, PoseTurn, NextSip;
        internal float Speed, DestinationX, DestinationZ;
        internal WildActivity Activity;
        internal WoodSource Tree;
        internal List<int> Route;
        internal int NextCell;
        internal bool IsWild => Body.IsAlive;
        internal int PresentedDraw => Body.LightningDraw>=0 ? Body.LightningDraw :
            Body.IsAirborne || Body.GroundShoved ? 248 : Body.IsDrowning || Body.GroundFire!=null || Body.IsPanicking ? 0 : Draw;
        internal WildPerson(float x,float z,int size) : this(x,z,size,null) { }

        internal WildPerson(float x,float z,int size,IslandSimulation map)
        {
            Body=new SimUnit(UnitRole.Wildman,x,z,size,Tribe.Neutral,map);
            PreviousX=Body.X;
            PreviousZ=Body.Z;
        }
    }

    internal sealed class WildConversion
    {
        internal readonly Tribe Owner;
        internal readonly float SourceX, SourceZ, X, Z;
        internal readonly int StartTurn;
        internal int ImpactTurn=>StartTurn+Flight.ReleaseTurn;
        internal readonly LandBridgeFlight Flight;
        internal bool EqualRange;
        internal const float Radius=2.75f;
        internal int NextPulse=-1, ExpiresAt=int.MaxValue;
        internal event Action<WildPerson> Recruited;
        internal void Announce(WildPerson person) => Recruited?.Invoke(person);

        internal WildConversion(Tribe owner, IPlayfield land, SimUnit shaman, float x, float z, int turn)
        {
            Owner = owner; StartTurn = turn; SourceX = shaman.X; SourceZ = shaman.Z;
            X = GridRoutes.Wrap(x, land.Size); Z = GridRoutes.Wrap(z, land.Size);
            Flight=new LandBridgeFlight(land,shaman,X,Z,TerrainSurface.SpellAltitude(land,X,Z));
        }

        internal void StartRecruitment(int seedPhase)
        {
            // Stagger simultaneous casts without consuming shared random numbers. Rotate
            // initiative by match and cast so no faction always gets the first choice.
            int wait = 1 + ((seedPhase + StartTurn + 3*(int)Owner) & 7);
            NextPulse = ImpactTurn + wait;
            ExpiresAt = ImpactTurn + (EqualRange || Owner == Tribe.Blue ? 18 : 22);
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<WildPerson> wildmen = new List<WildPerson>();
        private readonly List<WildConversion> conversions = new List<WildConversion>();
        private readonly int[] lastConvertTurn = { -100, -100, -100, -100 };
        private int recruitmentSeedPhase;
        private Random wildRandom;
        internal IReadOnlyList<WildPerson> Wildmen => wildmen;
        internal event Action<WildConversion> ConvertStarted;
        internal event Action<WildPerson,Tribe> WildmanConverted;
        internal float ConvertRange => CurrentSpellRange(32);
        internal bool IsConvertCasting => ConvertCastAge >= 0;
        internal int ConvertCastAge => ConvertCastAgeFor(Commander);
        internal int ConvertCastAgeFor(Tribe tribe)
        {
            int age = TickNumber - lastConvertTurn[(int)tribe];
            return age < CastingTurns ? age : -1;
        }

        internal void StartWildmen(IReadOnlyList<(float x, float z)> positions)
        {
            wildmen.Clear(); conversions.Clear(); Book.Reserved[17]=0;
            for (int i=0; i<lastConvertTurn.Length; i++) lastConvertTurn[i]=-100;
            wildRandom = new Random(2023);
            foreach (var p in positions)
            {
                double angle = wildRandom.NextDouble()*2*Math.PI;
                wildmen.Add(new WildPerson(p.x,p.z,world.Size,this) {
                    ChangesAt=TickNumber+wildRandom.Next(65,129), FacingX=(float)Math.Sin(angle),
                    FacingZ=(float)Math.Cos(angle), FrameOffset=wildRandom.Next(8),
                    Hunger=wildRandom.Next(32,64), Thirst=wildRandom.Next(29,58),
                    Speed=wildRandom.Next(38,54)/512f, ObserveAgain=TickNumber+wildRandom.Next(1,190)
                });
            }
        }

        internal CastTarget CheckConvertTarget(float x,float z) => CheckConvertTarget(Commander,Leader,x,z);

        private CastTarget CheckConvertTarget(Tribe tribe,SimUnit caster,float x,float z)
        {
            if (!IsFourTribeMatch || SkirmishEnded || caster == null || !caster.IsAlive || caster.CannotCastFromBody ||
                caster.GroundShoved || RivalCastAge(tribe)>=0 || FollowerCastAge(tribe)>=0 || ConvertCastAgeFor(tribe)>=0 ||
                (tribe==Commander && (IsShamanCasting || SpellShots(17)<=Book.Reserved[17])) ||
                float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return CastTarget.Blocked;
            float dx=GridRoutes.Delta(caster.X,x,world.Size), dz=GridRoutes.Delta(caster.Z,z,world.Size);
            float radius=CurrentSpellRange(32,caster);
            return dx*dx+dz*dz <= radius*radius ? CastTarget.Available : CastTarget.OutOfRange;
        }

        internal bool CastConvert(float x,float z) => CastConvert(Commander,x,z);
        internal bool CastConvert(Tribe tribe,float x,float z)
        {
            var caster = tribe==Tribe.Blue ? Shaman : enemies.Find(p=>p.Tribe==tribe && !p.IsGhost && p.Role==UnitRole.Shaman && p.IsAlive);
            if (CheckConvertTarget(tribe,caster,x,z)!=CastTarget.Available) return false;
            BeginMobileCast(caster,x,z);
            if (tribe==Commander) Book.Reserved[17]++;
            var spell = new WildConversion(tribe,world,caster,x,z,TickNumber){EqualRange=OnShores};
            lastConvertTurn[(int)tribe] = TickNumber;
            FollowDeck(caster,spell.Flight,spell.X,spell.Z);
            conversions.Add(spell);
            ConvertStarted?.Invoke(spell);
            return true;
        }

        internal bool TryCastNearestConvert(Tribe tribe)
        {
            if (tribe==Tribe.Blue || conversions.Exists(c=>c.Owner==tribe)) return false;
            var shaman = enemies.Find(p=>p.Tribe==tribe && !p.IsGhost && p.Role==UnitRole.Shaman && p.IsAlive);
            if (shaman==null) return false;
            var plan=OpeningFor(tribe);
            if (plan!=null) return HuntWildmen(plan,shaman);
            float range=CurrentSpellRange(32,shaman), best=range*range;
            WildPerson nearest=null;
            foreach (var person in wildmen)
            {
                if (!person.IsWild) continue;
                float d=WildDistance(shaman.X,shaman.Z,person);
                if (d>best) continue;
                nearest=person; best=d;
            }
            return nearest!=null && CastConvert(tribe,nearest.X,nearest.Z);
        }

        private bool HuntWildmen(InfernoOpening plan,SimUnit shaman)
        {
            if (shaman.InCombat || shaman.IsAirborne || shaman.IsDrowning || shaman.IsInsideHut && !shaman.InGuardTower || shaman.Boat!=null ||
                shaman.HasAttackOrder || RivalCastAge(plan.Owner)>=0 || FollowerCastAge(plan.Owner)>=0) return false;
            if (plan.WildWalkUntil>=TickNumber) return ContinueWildSearch(plan,shaman);
            if (!FindWildSector(plan,out int x,out int z) || !FindGroveGround(ref x,ref z)) return false;
            if (WildsNearCell(x,z,3)>0 && CastConvert(plan.Owner,x,z)) return true;
            if (shaman.InGuardTower || shaman.HasDestination || shaman.IsWaitingForRoute || !CanReachCell(shaman,x,z)) return false;
            SetMoveGoal(shaman,x,z);
            plan.WildTargetX=x;
            plan.WildTargetZ=z;
            plan.WildWalkUntil=TickNumber+720;
            return false;
        }

        // The survey starts from the main tower doorway. Its radius is expressed
        // in half-cells, and is tested against the centre of each 16-cell sector.
        private bool FindWildSector(InfernoOpening plan,out int x,out int z)
        {
            x=z=0;
            var home=plan.HomeTower;
            if (home==null) return false;
            var door=TrainingHut.Facing(home.Orientation,true);
            int ox=home.X+door.x,oz=home.Z+door.z;
            var sectors=new (int count,int sumX,int sumZ)[64];
            foreach (var person in wildmen)
            {
                if (!person.IsWild) continue;
                int px=GridRoutes.Nearest(person.X,world.Size),pz=GridRoutes.Nearest(person.Z,world.Size);
                ref var sector=ref sectors[(pz/16)*8+px/16];
                sector.count++;sector.sumX+=px;sector.sumZ+=pz;
            }
            int target=-1,bestCount=0,bestDistance=int.MaxValue;
            for (int i=0;i<sectors.Length;i++)
            {
                var group=sectors[i];
                if (group.count==0 || group.count<bestCount) continue;
                int dx=(int)GridRoutes.Delta(ox,i%8*16+8,world.Size)*2;
                int dz=(int)GridRoutes.Delta(oz,i/8*16+8,world.Size)*2;
                int distance=(int)Math.Sqrt(dx*dx+dz*dz);
                if (distance>plan.WildExpansion || group.count==bestCount && distance>=bestDistance) continue;
                target=i; bestCount=group.count;bestDistance=distance;
            }
            if (target<0) return false;
            var chosen=sectors[target];
            x=chosen.sumX/chosen.count;
            z=chosen.sumZ/chosen.count;
            return true;
        }

        private bool FindGroveGround(ref int x,ref int z)
        {
            if (world.GetHeight(x,z)>world.WaterHeight) return true;
            // The original visits two rings around a flooded sector mean, starting
            // at the southwest corner and advancing east along its first edge.
            for (int i=0;i<24;i++)
            {
                var (dx,dz)=TowerSearchOffset(i);
                int landX=GridRoutes.Wrap(x-dz,world.Size),landZ=GridRoutes.Wrap(z+dx,world.Size);
                if (world.GetHeight(landX,landZ)<=world.WaterHeight) continue;
                x=landX;
                z=landZ;
                return true;
            }
            return false;
        }

        private static readonly (int x,int z)[] groveOffsets={(3,0),(-3,0),(0,3),(0,-3)};

        private bool ContinueWildSearch(InfernoOpening plan,SimUnit shaman)
        {
            int x=plan.WildTargetX,z=plan.WildTargetZ;
            int best=WildsNearCell(x,z,3);
            foreach (var offset in groveOffsets)
            {
                int nx=GridRoutes.Wrap(x+offset.x,world.Size),nz=GridRoutes.Wrap(z+offset.z,world.Size);
                int count=WildsNearCell(nx,nz,3);
                if (count<=best) continue;
                best=count;
                plan.WildTargetX=nx;
                plan.WildTargetZ=nz;
            }
            if (shaman.HasDestination || shaman.IsWaitingForRoute)
            {
                if (best<=2)
                {
                    int sx=GridRoutes.Nearest(shaman.X,world.Size),sz=GridRoutes.Nearest(shaman.Z,world.Size);
                    if (WildsNearCell(sx,sz,2)<=3) return false;
                    plan.WildTargetX=sx;
                    plan.WildTargetZ=sz;
                }
            }
            else if (best==0)
            {
                plan.WildWalkUntil=-1;
                return false;
            }
            if (!CastConvert(plan.Owner,plan.WildTargetX,plan.WildTargetZ)) return false;
            plan.WildWalkUntil=-1;
            return true;
        }

        private int WildsNearCell(int x,int z,int radius)
        {
            int count=0;
            foreach(var person in wildmen)
            {
                if (!person.IsWild) continue;
                if (Math.Abs(GridRoutes.Delta(x,GridRoutes.Nearest(person.X,world.Size),world.Size))<=radius &&
                    Math.Abs(GridRoutes.Delta(z,GridRoutes.Nearest(person.Z,world.Size),world.Size))<=radius) count++;
            }
            return count;
        }

        private void RecruitWildman(WildPerson person,Tribe tribe,bool seekCamp=false)
        {
            person.Body.Life=0;
            person.Route=null;
            var brave = AddSettlementBrave(tribe,person.X,person.Z);
            brave.ConversionFlashTurn = TickNumber;
            brave.SeekingCamp=OnShores && seekCamp;
            WildmanConverted?.Invoke(person,tribe);
        }

        private void RecruitAtOpeningCircles()
        {
            if (computerOpenings==null || TickNumber<17 || TickNumber>35) return;
            int radius=(TickNumber-OpeningCircleTurn)*160;
            foreach (var person in wildmen)
            {
                if (!person.IsWild) continue;
                int x=GridRoutes.Nearest(person.X,world.Size),z=GridRoutes.Nearest(person.Z,world.Size);
                for (int tribe=0;tribe<tribalHomes.Length;tribe++)
                {
                    // An extinguished circle cannot recruit. A paid Convert
                    // already in flight is a separate event and still lands.
                    if (TribeDefeated((Tribe)tribe))continue;
                    var home=tribalHomes[tribe];
                    int dx=(int)GridRoutes.Delta(home.x,x,world.Size),dz=(int)GridRoutes.Delta(home.z,z,world.Size);
                    if (Math.Abs(dx)>3 || Math.Abs(dz)>3 || dx*dx+dz*dz>13) continue;
                    int rx=(2*dx-1)*256,rz=(2*dz-1)*256;
                    if (rx*rx+rz*rz>=radius*radius) continue;
                    RecruitWildman(person,(Tribe)tribe);
                    break;
                }
            }
        }

        private float WildDistance(float x,float z,WildPerson p)
        {
            float dx=GridRoutes.Delta(x,p.X,world.Size), dz=GridRoutes.Delta(z,p.Z,world.Size);
            return dx*dx+dz*dz;
        }

        private WildPerson NextWildman(WildConversion spell)
        {
            float best=float.PositiveInfinity;
            WildPerson nearest=null;
            foreach (var person in wildmen)
            {
                if (!person.IsWild) continue;
                float d=WildDistance(spell.X,spell.Z,person);
                if (d>WildConversion.Radius*WildConversion.Radius) continue;
                if (d>=best) continue;
                nearest=person; best=d;
            }
            return nearest;
        }

        private void AdvanceConversions()
        {
            // Resolve ties in casting order. Each successful pulse renews this
            // spell alone, including a recruit arriving on its final turn.
            for (int i = 0; i < conversions.Count;)
            {
                var spell = conversions[i];
                if (TickNumber == spell.ImpactTurn)
                {
                    spell.StartRecruitment(recruitmentSeedPhase);
                    DeliverShot(spell.Owner,17);
                }
                if ((!OnShores || !TribeDefeated(spell.Owner)) && TickNumber == spell.NextPulse)
                {
                    spell.NextPulse += 8;
                    var person = NextWildman(spell);
                    if (person != null)
                    {
                        RecruitWildman(person, spell.Owner,seekCamp:true);
                        spell.ExpiresAt = TickNumber + 18;
                        spell.Announce(person);
                    }
                }
                if (TickNumber >= spell.ExpiresAt) conversions.RemoveAt(i);
                else i++;
            }
        }

        internal void AdvanceWildmen()
        {
            if (!IsFourTribeMatch || wildRandom==null) return;
            RecruitAtOpeningCircles();
            AdvanceConversions();
            foreach (var person in wildmen)
            {
                person.PreviousX=person.X;
                person.PreviousZ=person.Z;
                var body=person.Body;
                if (!body.IsAlive) continue;
                AdvancePose(body);
                if (!body.IsAlive || body.IsAirborne || body.GroundShoved || body.IsDrowning || body.GroundFire!=null)
                {
                    RestWild(person,16);
                    continue;
                }
                if (body.IsPanicking)
                {
                    if (person.ChangesAt!=body.PanicUntil) RestWild(person,body.PanicUntil-TickNumber);
                    continue;
                }
                Wander(person);
            }
        }
    }
}
