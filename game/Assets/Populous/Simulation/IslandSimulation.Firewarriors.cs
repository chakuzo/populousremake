using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class FirewarriorShot
    {
        internal readonly SimUnit Shooter, Target;
        internal readonly SummonedAngel Angel;
        internal readonly DakiniBuilding Wall;
        internal readonly int ReleaseTurn;
        internal readonly bool Strikes, FromTower;
        internal float X, Z, PreviousX, PreviousZ;
        internal int Altitude, PreviousAltitude;

        internal FirewarriorShot(SimUnit shooter,SimUnit target,int turn,bool strikes,float x,float z,int altitude,SummonedAngel angel=null,DakiniBuilding wall=null)
        {
            Angel=angel; Wall=wall; Shooter=shooter;
            Target=target;
            ReleaseTurn=turn;
            Strikes=strikes;
            FromTower=shooter.InGuardTower;
            X=PreviousX=x;
            Z=PreviousZ=z;
            Altitude=PreviousAltitude=altitude;
        }
    }

    public sealed partial class SimUnit
    {
        internal int FirewarriorReleaseTurn = -1000, NextFireTurn, MarchAfterVolley;
        internal bool HasSpecialAttacker, AutoVolley;
        internal int FirewarriorDraw(int turn) => Role == UnitRole.Firewarrior && turn-FirewarriorReleaseTurn < 5 ? 56 : -1;
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<FirewarriorShot> firewarriorShots = new List<FirewarriorShot>();
        internal IReadOnlyList<FirewarriorShot> FirewarriorShots => firewarriorShots;
        internal event Action<FirewarriorShot> FirewarriorTrail;
        internal event Action<SimUnit> FirewarriorFired;
        internal event Action<SimUnit> FirewarriorHit;
        internal event Action<FirewarriorShot> FirewarriorWallHit;

        internal bool OrderFirewarriorAttack(SimUnit shooter,SimUnit target)
        {
            if (!IsFourTribeMatch || SkirmishEnded || shooter == null || shooter.Role != UnitRole.Firewarrior ||
                !shooter.IsAlive || shooter.IsInsideHut || shooter.IsAirborne || CommittedToEncounter(shooter) || target == null || !target.IsAlive ||
                target.IsInsideHut || target.IsInvisible || Allied(shooter.Tribe,target.Tribe) || !InRoster(shooter) || !InRoster(target)) return false;
            shooter.AutoVolley=false;
            if (shooter.HasAttackOrder && shooter.AttackTarget == target) return true;
            ClearCurrentOrder(shooter);
            shooter.Stop();
            shooter.AttackTarget=target;
            shooter.HasAttackOrder=true;
            return true;
        }

        private bool InRoster(SimUnit unit) => unit == Shaman || braves.Contains(unit) || enemies.Contains(unit);

        private void AdvanceFirewarriors()
        {
            foreach (var person in braves) PrepareRangedVolley(person);
            foreach (var person in enemies) PrepareRangedVolley(person);
            for (int i=firewarriorShots.Count-1; i>=0; i--)
                if (AdvanceBolt(firewarriorShots[i])) firewarriorShots.RemoveAt(i);
        }

        private void PrepareRangedVolley(SimUnit shooter)
        {
            if (shooter.Role != UnitRole.Firewarrior || shooter.IsGhost || shooter.DefendingMelee || shooter.ListeningTo!=null) return;
            if (angels.Count>0 || shooter.SkyTarget!=null)
                if (DefendSky(shooter)) return;
            if (shooter.AutoVolley)
            {
                if (!shooter.IsAlive || shooter.IsAirborne || shooter.GroundShoved || shooter.IsInsideHut ||
                    shooter.IsPanicking || shooter.InCombat || shooter.Boat!=null || TickNumber<shooter.NextFireTurn) return;
                if (!TryAutomaticVolley(shooter,null)) CancelAttack(shooter);
                return;
            }
            if (shooter.BuildingTarget is DakiniBuilding wall)
            {
                if (wall.Destroyed || wall.IsMarkedPlan || !shooter.IsAlive || shooter.IsAirborne || shooter.GroundShoved ||
                    shooter.IsInsideHut || shooter.InCombat || shooter.IsPanicking || shooter.Boat!=null) return;
                var aim=wall.ShotTarget;
                if (!CanFireFromGround(shooter,aim.x,aim.z))
                {
                    if (!shooter.HasDestination) OrderWallApproach(shooter,wall);
                    SeekFiringPosition(shooter,aim.x,aim.z,0);
                    return;
                }
                shooter.AtBuilding=shooter.HittingBuilding=false;
                shooter.Stop();
                Face(shooter,aim.x,aim.z);
                if (TickNumber>=shooter.NextFireTurn)
                {
                    ReleaseVolley(shooter,null,null,wall);
                    shooter.AutoVolley=!shooter.BuildingAreaOrder && !wall.IsPrison;
                }
                return;
            }
            if (shooter.ListeningTo!=null) return;
            if (shooter.Boat!=null)
            {
                PrepareEmbarkedVolley(shooter);
                return;
            }
            if (!shooter.HasAttackOrder) return;
            var target=shooter.AttackTarget;
            if (!shooter.IsAlive || target == null || !target.IsAlive || target.IsInsideHut || Allied(target.Tribe,shooter.Tribe))
            {
                CancelAttack(shooter);
                shooter.Stop();
                return;
            }
            if (shooter.IsAirborne || shooter.GroundShoved || shooter.IsInsideHut || shooter.InCombat || shooter.IsPanicking) return;
            int lift=(int)(target.Boat?.PassengerHeight ?? target.AirHeight);
            if (!CanFireFromGround(shooter,target.X,target.Z,lift))
            {
                // Keep a good approach as long as its endpoint still has a clear shot.
                if (shooter.IsMoving && shooter.HasDestination && !shooter.HoldingGround &&
                    CanFireAt(shooter.GoalX,shooter.GoalZ,target.X,target.Z,lift)) return;
                Chase(shooter,target);
                SeekFiringPosition(shooter,target.X,target.Z,lift);
                return;
            }
            shooter.Stop();
            Face(shooter,target.X,target.Z);
            if (TickNumber < shooter.NextFireTurn) return;
            ReleaseVolley(shooter,target,null);
        }

        private static int VolleyElevationBonus(int altitude) =>
            altitude<256 ? 0 : Math.Min(4,(altitude+128)/256);

        private int MarchingVolleyCells(SimUnit shooter)
        {
            int altitude=TerrainSurface.SpellAltitude(world,shooter.X,shooter.Z);
            return altitude<128 ? 1 : altitude<640 ? 2 : 3;
        }

        private float GroundVolleyRange(SimUnit shooter) =>
            4.5f+VolleyElevationBonus(TerrainSurface.SpellAltitude(world,shooter.X,shooter.Z));

        // A warrior on a ledge can be in range from below even if nobody can stand beside them.
        private void SeekFiringPosition(SimUnit shooter,float targetX,float targetZ,int lift)
        {
            if (shooter.HoldingGround || !shooter.IsWaitingForRoute ||
                !shooter.FailedRouteNeedsFooting(TickNumber) && (TickNumber&127)!=0) return;
            int tx=GridRoutes.Nearest(targetX,world.Size),tz=GridRoutes.Nearest(targetZ,world.Size);
            int gx=-1,gz=-1;
            float best=float.MaxValue;
            for (int dz=-9;dz<=9;dz++)
            for (int dx=-9;dx<=9;dx++)
            {
                int x=GridRoutes.Wrap(tx+dx,world.Size),z=GridRoutes.Wrap(tz+dz,world.Size);
                float d=CellDistance(shooter.X,shooter.Z,x,z);
                if (d>=best || world.Buildings.Contains(x,z) || GridRoutes.WalkHeight(world,x,z)<=world.WaterHeight+1 ||
                    !CanFireAt(x,z,targetX,targetZ,lift) || !CanReachCell(shooter,x,z)) continue;
                gx=x;gz=z;best=d;
            }
            if (gx>=0) SetMoveGoal(shooter,gx,gz);
        }

        private bool CanFireFromGround(SimUnit shooter,float targetX,float targetZ,int targetLift=0,int startLift=0) =>
            CanFireAt(shooter.X,shooter.Z,targetX,targetZ,targetLift,startLift);

        private bool CanFireAt(float x,float z,float targetX,float targetZ,int targetLift,int startLift=0)
        {
            float dx=GridRoutes.Delta(x,targetX,world.Size);
            float dz=GridRoutes.Delta(z,targetZ,world.Size);
            float span=Math.Max(Math.Abs(dx),Math.Abs(dz));
            if (span>8.5f) return false;
            int start=TerrainSurface.SpellAltitude(world,x,z)+startLift;
            if (span>4.5f+VolleyElevationBonus(start)) return false;
            return VolleyLineClear(x,z,dx,dz,start,targetLift);
        }

        private bool VolleyLineClear(float x,float z,float dx,float dz,int start,int targetLift)
        {
            // In the ridge controls a four-cell shot sampled five segments and a six-cell
            // shot sampled eight. A hollow below the line never obstructed the volley.
            int segments=(int)(Math.Sqrt(dx*dx+dz*dz)*512/384);
            if (segments<2) return true;
            int end=TerrainSurface.SpellAltitude(world,x+dx,z+dz)+targetLift;
            for (int i=1;i<segments;i++)
            {
                float t=(float)i/segments;
                int ridge=TerrainSurface.SpellAltitude(world,x+dx*t,z+dz*t);
                if (ridge>start+(end-start)*t+140) return false;
            }
            return true;
        }

        private bool CanFireFromBasket(SimUnit shooter,SimUnit target)
        {
            return !target.IsDrowning && CanFireFromGround(shooter,target.X,target.Z,
                (int)(target.Boat?.PassengerHeight ?? target.AirHeight),(int)shooter.Boat.PassengerHeight);
        }

        private void PrepareEmbarkedVolley(SimUnit shooter)
        {
            if (!shooter.IsAlive || shooter.Boat.IsThrown || shooter.IsAirborne || shooter.IsPanicking ||
                TickNumber<shooter.NextFireTurn) return;
            if (shooter.VoyageBuilding is DakiniBuilding roof && shooter.Boat.IsBalloon && !roof.IsMarkedPlan)
            {
                var aim=roof.ShotTarget;
                if (roof.Destroyed || !CanFireFromGround(shooter,aim.x,aim.z,startLift:(int)shooter.Boat.PassengerHeight)) return;
                Face(shooter,aim.x,aim.z);
                ReleaseVolley(shooter,null,null,roof);
                return;
            }
            int radius=shooter.Boat.IsBalloon ? 5 : 4;
            var target=shooter.VoyageTarget;
            if (target==null && (TickNumber&3)!=1) return;
            if (target!=null && (!target.IsAlive || target.IsInsideHut || target.IsInvisible || Allied(target.Tribe,shooter.Tribe)))
            {
                shooter.VoyageTarget=null;
                target=null;
            }
            bool seeking=target!=null && shooter.Boat.IsBalloon && TickNumber>shooter.NextFireTurn;
            if (seeking && (TickNumber&3)!=0) return;
            if (target==null) target=SentryTarget(shooter,radius);
            if (target==null || (shooter.Boat.IsBalloon ? !CanFireFromBasket(shooter,target) : !InSightSquare(shooter,target,radius))) return;
            Face(shooter,target.X,target.Z);
            ReleaseVolley(shooter,target,null);
            // A named target released on turns 298, 299 or 300 fired again on 326.
            if (shooter.VoyageTarget!=null && shooter.Boat.IsBalloon)
                shooter.NextFireTurn=((TickNumber+3)&~3)+26;
        }

        private bool InSightSquare(SimUnit shooter,SimUnit target,float radius)
        {
            return InSightSquare(shooter,target.X,target.Z,radius);
        }

        private bool InSightSquare(SimUnit shooter,float x,float z,float radius)
            => InSightSquare(shooter.X,shooter.Z,x,z,radius);

        private bool InSightSquare(float originX,float originZ,float x,float z,float radius)
        {
            int size=world.Size;
            int dx=(int)GridRoutes.Delta(PersonCell(originX),PersonCell(x),size);
            int dz=(int)GridRoutes.Delta(PersonCell(originZ),PersonCell(z),size);
            return Math.Abs(dx)<=radius && Math.Abs(dz)<=radius;
        }

        private void ReleaseVolley(SimUnit shooter,SimUnit target,SummonedAngel angel,DakiniBuilding wall=null,bool marching=false)
        {
            // TF2_HAS_SPECIAL_ATTACKER belongs to the target. A later lookout from
            // another tribe still recognizes it after the first Firewarrior is gone.
            bool automatic=marching || shooter.AutoVolley || shooter.Sheltered && shooter.Residence?.IsHouse==true;
            if (target!=null && (automatic || shooter.InGuardTower || shooter.Boat!=null && shooter.VoyageTarget==null))
                target.HasSpecialAttacker=true;
            if (wall!=null) wall.HasSpecialAttacker=true;
            shooter.FirewarriorReleaseTurn=TickNumber;
            if (marching) shooter.MarchAfterVolley=TickNumber+(OnShores?2:6);
            int interval;
            if (shooter.InGuardTower) interval=40;
            else if (wall!=null) interval=wall.IsPrison || shooter.BuildingAreaOrder || shooter.VoyageBuilding==wall ? 28 : 32;
            else if (shooter.Boat!=null) interval=shooter.VoyageTarget==null ? 32 : 28;
            else interval=automatic ? 32 : 28;
            // Slow repeat attacks against people in skirmishes. Structure
            // volleys, projectile flight and the first release keep their timing.
            if(OnShores && target!=null)interval+=4;
            if (angel!=null) interval=21;
            shooter.NextFireTurn=TickNumber+interval;
            float ox=shooter.FacingZ*(96f/512), oz=-shooter.FacingX*(96f/512);
            int height=TerrainSurface.SpellAltitude(world,shooter.X,shooter.Z)+16+shooter.TowerDeckHeight+(int)(shooter.Boat?.PassengerHeight ?? 0);
            for (int side=-1; side<=1; side+=2)
                firewarriorShots.Add(new FirewarriorShot(shooter,target,TickNumber,side==1,
                    GridRoutes.Wrap(shooter.X+side*ox,world.Size),GridRoutes.Wrap(shooter.Z+side*oz,world.Size),height,angel,wall));
            FirewarriorFired?.Invoke(shooter);
        }

        private bool AdvanceBolt(FirewarriorShot shot)
        {
            var target=shot.Target;
            if (TickNumber-shot.ReleaseTurn>32 || (shot.Wall!=null ? shot.Wall.Destroyed :
                shot.Angel!=null ? !shot.Angel.Alive : !target.IsAlive || target.IsInsideHut)) return true;
            FirewarriorTrail?.Invoke(shot);
            var destination=shot.Wall?.ShotTarget;
            float targetX=destination?.x ?? shot.Angel?.X ?? target.X, targetZ=destination?.z ?? shot.Angel?.Z ?? target.Z;
            int dx=(int)Math.Round(GridRoutes.Delta(shot.X,targetX,world.Size)*512);
            int dz=(int)Math.Round(GridRoutes.Delta(shot.Z,targetZ,world.Size)*512);
            int altitude=shot.Angel!=null ? (int)shot.Angel.Altitude :
                TerrainSurface.SpellAltitude(world,targetX,targetZ)+(int)(target?.Boat?.PassengerHeight ?? target?.AirHeight ?? 0)+16;
            int dy=altitude-shot.Altitude;
            if ((long)dx*dx+(long)dz*dz+(long)dy*dy <= 512*512)
            {
                if (shot.Strikes)
                {
                    if (shot.Wall!=null)
                    {
                        shot.Wall.Hit(shot.FromTower ? 400 : 100,shot.Shooter.Tribe);
                        SplashVolleyCell(shot,targetX,targetZ);
                        FirewarriorWallHit?.Invoke(shot);
                    }
                    else if (shot.Angel!=null)
                    {
                        DamageAngel(shot.Angel,580,shot.Shooter);
                    }
                    else StrikeWithVolley(shot);
                }
                return true;
            }
            shot.PreviousX=shot.X;
            shot.PreviousZ=shot.Z;
            shot.PreviousAltitude=shot.Altitude;
            var step=LandBridgeFlight.StepToward(dx,dy,dz,512);
            shot.X=GridRoutes.Wrap(shot.X+step.x/512f,world.Size);
            shot.Z=GridRoutes.Wrap(shot.Z+step.z/512f,world.Size);
            shot.Altitude=Math.Max(shot.Altitude+step.y,TerrainSurface.SpellAltitude(world,shot.X,shot.Z)+16);
            return false;
        }

        private void StrikeWithVolley(FirewarriorShot shot)
        {
            var victim=shot.Target;
            int bonus=victim.Role switch
            {
                UnitRole.Shaman when victim.Boat!=null=>victim.MaxLife/2,
                UnitRole.Warrior=>shot.FromTower ? 18 : 4,
                _=>shot.FromTower ? 400 : 100
            };
            float x=victim.X,z=victim.Z;
            ApplyVolleyHit(shot,victim,100+bonus);
            SplashVolleyCell(shot,x,z);
        }

        private void SplashVolleyCell(FirewarriorShot shot,float targetX,float targetZ)
        {
            int x=GridRoutes.Nearest(targetX,world.Size),z=GridRoutes.Nearest(targetZ,world.Size);
            bool InImpactCell(float px,float pz) => GridRoutes.Nearest(px,world.Size)==x && GridRoutes.Nearest(pz,world.Size)==z;
            void HitBystander(SimUnit person)
            {
                if (person==shot.Target || !person.IsAlive || Allied(person.Tribe,shot.Shooter.Tribe)) return;
                if (person.InGuardTower)
                {
                    // The bolt reaches the open bay even when aimed at a person below.
                    var tower=person.Residence;
                    if (!person.IsShielded && tower.X==x && tower.Z==z)
                        ApplyPersonDamage(person,100,2,shot.Shooter.Tribe,keepTowerSeat:true);
                }
                else if (!person.IsInsideHut && InImpactCell(person.X,person.Z))
                    ApplyVolleyHit(shot,person,100);
            }
            HitBystander(Shaman);
            for(int i=0;i<ActiveBraveCount;i++)HitBystander(braves[i]);
            foreach(var person in enemies)HitBystander(person);
            foreach(var hull in boats)
                if (hull.Life>0 && !Allied(hull.Tribe,shot.Shooter.Tribe) && InImpactCell(hull.X,hull.Z))
                    hull.Life=Math.Max(0,hull.Life-100);
        }

        private void ApplyVolleyHit(FirewarriorShot shot,SimUnit victim,int damage)
        {
            bool keepsFooting=!victim.IsAirborne && victim.Role is UnitRole.Warrior or UnitRole.Preacher;
            var deck=victim.Boat;
            if (!victim.IsShielded)
            {
                if (keepsFooting) DamagePerson(victim,damage,attacker:shot.Shooter.Tribe);
                else ApplyBlow(victim,damage,shot.Shooter.Tribe);
            }
            bool fatal=!victim.IsAlive && !victim.IsGhost && victim.Role!=UnitRole.Wildman;
            if (victim==shot.Target) FirewarriorHit?.Invoke(victim);
            if (!fatal && (!victim.IsAlive || deck!=null || keepsFooting)) return;
            var body=deck!=null ? ReleaseImpactPassenger(victim,deck) : blastThrows.Find(p=>p.Unit==victim);
            bool interruptWalk=body==null || body.SlopeFall || body.GroundDrop;
            if (body==null)
            {
                InterruptMeleePush(victim);
                body=new BlastThrow{Unit=victim,LaunchTurn=TickNumber,Altitude=TerrainSurface.SpellAltitude(world,victim.X,victim.Z)+(int)victim.AirHeight};
                blastThrows.Add(body);
                // A moving follower carries their last ground velocity into either a
                // surviving or fatal shot. A departing rider carries the exit jump instead.
                body.SpeedX=victim.GroundVelocityX;
                body.SpeedZ=victim.GroundVelocityZ;
            }
            if (interruptWalk)
            {
                body.SlopeFall=false;
                body.GroundDrop=false;
                victim.FallingWithGround=false;
                body.LaunchTurn=TickNumber;
                if (!fatal && victim.HasAttackOrder && victim.AttackTarget == shot.Shooter)
                {
                    // An explicit attack order resumes when the surviving fighter lands.
                    victim.TribalFight?.Leave(victim);
                    if (victim.InCombat) EndMelee(victim);
                }
                else if (!fatal)
                {
                    var march=victim.InterruptedMarch ?? GroundMarch(victim);
                    ClearCurrentOrder(victim);
                    victim.InterruptedMarch=march;
                }
                victim.Stop();
            }
            int dx=(int)Math.Round(GridRoutes.Delta(shot.Shooter.X,victim.X,world.Size)*512);
            int dz=(int)Math.Round(GridRoutes.Delta(shot.Shooter.Z,victim.Z,world.Size)*512);
            bool warrior=!fatal && victim.Role==UnitRole.Warrior;
            var push=LandBridgeFlight.OffsetInDirection(dx,dz,warrior ? 0 : SlopeAdjustedImpulse(victim,dx,dz,64));
            // A follower moving at 180 carried a flat shot at 248. A basket exit
            // at 160 carried a 76-unit downhill shot at 236.
            bool thrownFromDeck=fatal && deck!=null;
            body.SpeedX+=push.x;
            body.SpeedZ+=push.z;
            body.SpeedY=Math.Min(512,body.SpeedY+(warrior?36:110));
            body.Death=fatal ? FlightDeath.Volley : FlightDeath.None;
            body.Attacker=shot.Shooter.Tribe;
            body.ClearVehicleExit();
            body.PulseTurn=TickNumber+1;
            body.Sliding=false;
            body.FellFromSlide=false;
            victim.GroundShoved=false;
            victim.GroundContactTurn=-1;
            victim.IsAirborne=true;
            victim.AirDraw=victim.Role==UnitRole.Shaman ? (thrownFromDeck ? 488 : 584) : (thrownFromDeck ? 152 : 296);
        }
    }
}
