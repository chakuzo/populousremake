using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class BlastShot
    {
        internal readonly Tribe Owner;
        internal readonly bool GroundBurst;
        internal readonly bool ArenaCast;
        internal const int LaunchAge = LandBridgeFlight.ShotStartTurn;
        internal readonly int Windup;
        internal readonly int StartTurn, TargetAltitude;
        internal float TargetX { get; private set; }
        internal float TargetZ { get; private set; }
        internal int ImpactTurn { get; private set; }
        internal int LegLaunchTurn { get; private set; }
        internal bool IsDeflected => LegLaunchTurn!=StartTurn+Windup;
        internal int SourceAltitude { get; private set; }
        internal float SourceX { get; private set; }
        internal float SourceZ { get; private set; }
        private readonly SimUnit elevatedCaster;

        private readonly List<(float x, float z, int altitude)> flight = new List<(float, float, int)>();

        internal BlastShot(IPlayfield world, int turn, float x, float z, float dx, float dz, Tribe owner=Tribe.Blue, SimUnit elevatedCaster=null, bool arenaCast=false, bool shoreClock=false)
        {
            Owner=owner;
            ArenaCast=arenaCast;
            StartTurn = turn;
            Windup=shoreClock?LandBridgeFlight.ShoreLaunch:LaunchAge;
            LegLaunchTurn=turn+Windup;
            TargetX = x + dx;
            TargetZ = z + dz;
            TargetAltitude = TerrainSurface.SpellAltitude(world, TargetX, TargetZ);
            this.elevatedCaster=elevatedCaster;
            TraceFlight(world,x,z,elevatedCaster==null ? TerrainSurface.SpellAltitude(world,x,z) : TerrainSurface.ProjectileOriginHeight(world,elevatedCaster));
        }

        internal BlastShot(IPlayfield world,int turn,SimBoat wreck)
            : this(world,turn-LaunchAge,wreck.X,wreck.Z,0,0,wreck.Tribe)
        {
            GroundBurst=true;
            ImpactTurn=turn+1;
        }

        internal void UpdateElevatedLaunch(IPlayfield world,int turn)
        {
            if (elevatedCaster==null || turn!=StartTurn+Windup-1 || !elevatedCaster.IsAlive) return;
            TraceFlight(world,elevatedCaster.X,elevatedCaster.Z,TerrainSurface.ProjectileOriginHeight(world,elevatedCaster));
        }

        private void TraceFlight(IPlayfield world,float x,float z,int casterAltitude)
        {
            flight.Clear();
            TraceLeg(world,x,z,casterAltitude);
        }

        internal void Deflect(IPlayfield world,float dx,float dz)
        {
            LegLaunchTurn=ImpactTurn;
            float x=GridRoutes.Wrap(TargetX,world.Size),z=GridRoutes.Wrap(TargetZ,world.Size);
            TargetX=GridRoutes.Wrap(x+dx,world.Size);
            TargetZ=GridRoutes.Wrap(z+dz,world.Size);
            TraceLeg(world,x,z,TargetAltitude);
        }

        private void TraceLeg(IPlayfield world,float x,float z,int casterAltitude)
        {
            SourceX=x;
            SourceZ=z;
            SourceAltitude=casterAltitude+96;
            flight.Add((x,z,SourceAltitude));
            float dx=GridRoutes.Delta(x,TargetX,world.Size),dz=GridRoutes.Delta(z,TargetZ,world.Size);
            int targetX = (int)Math.Round(dx * 512), targetZ = (int)Math.Round(dz * 512);
            int rawX = 0, rawZ = 0, altitude = SourceAltitude;
            int speed=Windup==LaunchAge?1000:1333;
            while (true)
            {
                int leftX = targetX - rawX, leftZ = targetZ - rawZ, leftY = TargetAltitude - altitude;
                if ((long)leftX * leftX + (long)leftZ * leftZ + (long)leftY * leftY < speed * speed)
                    break;
                var step = LandBridgeFlight.StepToward(leftX, leftY, leftZ, speed);
                rawX += step.x;
                rawZ += step.z;
                float nextX = x + rawX / 512f, nextZ = z + rawZ / 512f;
                int nextAltitude = Math.Max(altitude + step.y, TerrainSurface.SpellAltitude(world, nextX, nextZ));
                if (step.x == 0 && step.z == 0 && nextAltitude == altitude) break;
                altitude = nextAltitude;
                flight.Add((nextX, nextZ, altitude));
            }
            flight.Add((x+dx, z+dz, TargetAltitude));
            ImpactTurn = StartTurn + Windup + flight.Count;
        }

        internal (float x, float z, int altitude) PositionAtAge(int age)
        {
            return flight[Math.Max(0, Math.Min(flight.Count - 1, age - Windup))];
        }
    }

    public sealed partial class IslandSimulation
    {
        private enum ExplosionSource { Other, Shaman, Lightning, Firestorm }

        private enum FlightDeath { None, Volley, Blast }

        private sealed class BlastThrow
        {
            internal SimUnit Unit;
            internal Tribe? Attacker;
            internal int Altitude, SpeedX, SpeedY, SpeedZ;
            internal int PulseTurn, LaunchTurn, ReleaseTurn=-1;
            internal bool DeckEjection,SlopeFall,GroundDrop;
            internal int WalkAfterLandingX = -1, WalkAfterLandingZ, LandingBeachX = -1, LandingBeachZ;
            internal SimBoat LandingFrom;
            internal int StepDelay;
            internal float ExitX,ExitZ;
            internal bool Sliding,FleeingExit,GroundedExit,ReleasedByPlayer,BeachContact;
            internal bool FellFromSlide,DragonFlame;
            internal bool ShowBlastFlight, LightningWave,WindEjection, RetainsOrder;
            internal FlightDeath Death;
            internal bool CarriesCasualty => Death!=FlightDeath.None;
            internal int DrawStepY;

            internal void ClearVehicleExit()
            {
                LandingFrom=null;
                WalkAfterLandingX=-1;
                LandingBeachX=-1;
                FleeingExit=false;
                GroundedExit=false;
                ReleasedByPlayer=false;
                BeachContact=false;
            }
        }

        private readonly List<BlastShot> blastShots = new List<BlastShot>();
        private readonly List<BlastThrow> blastThrows = new List<BlastThrow>();
        private int? lastBlast { get=>Book.Blast; set=>Book.Blast=value; }
        internal int BlastCharges { get=>Book.Ready[2]; private set=>Book.Ready[2]=value; }
        internal bool IsBlastCasting => lastBlast.HasValue && TickNumber - lastBlast.Value < CastingTurns;
        internal float BlastRange => CurrentSpellRange(12);
        internal event Action<BlastShot> BlastStarted;
        internal event Action<SimUnit> BlastThrowStarted;
        internal event Action<SimUnit> BlastScorched;

        internal CastTarget CheckBlastTarget(float x, float z)
        {
            if (!IsSkirmish || SkirmishEnded || !Leader.IsAlive || Leader.CannotCastFromBody ||
                IsShamanCasting || BlastCharges <= Book.Reserved[2]) return CastTarget.Blocked;
            float dx = GridRoutes.Delta(Leader.X, x, world.Size);
            float dz = GridRoutes.Delta(Leader.Z, z, world.Size);
            float distance = dx * dx + dz * dz;
            if (float.IsNaN(distance)) return CastTarget.Blocked;
            return distance <= BlastRange * BlastRange ? CastTarget.Available : CastTarget.OutOfRange;
        }

        internal bool CastBlast(float x, float z)
        {
            if (CheckBlastTarget(x, z) != CastTarget.Available) return false;
            lastBlast=TickNumber;
            if (IsFourTribeMatch) Book.Reserved[2]++;
            else BlastCharges--;
            BeginBlast(Leader,x,z);
            return true;
        }

        private void BeginBlast(SimUnit caster,float x,float z,bool arenaCast=false)
        {
            BeginMobileCast(caster,x,z);
            var shot=new BlastShot(world,TickNumber,caster.X,caster.Z,
                GridRoutes.Delta(caster.X,x,world.Size),GridRoutes.Delta(caster.Z,z,world.Size),caster.Tribe,
                caster.Boat!=null || caster.InGuardTower ? caster : null,arenaCast,OnShores);
            blastShots.Add(shot);
            BlastStarted?.Invoke(shot);
        }

        private void AdvanceBlast()
        {
            AdvanceClashes();
            AdvancePushes();
            for (int i = blastShots.Count - 1; i >= 0; i--)
            {
                var shot = blastShots[i];
                shot.UpdateElevatedLaunch(world,TickNumber);
                int age = TickNumber - shot.ImpactTurn;
                if (age==0 && !shot.GroundBurst && TryShieldDeflection(shot.Owner,shot.TargetX,shot.TargetZ,out var direction))
                {
                    shot.Deflect(world,direction.dx,direction.dz);
                    continue;
                }
                if (age == 0 && IsFourTribeMatch && !shot.GroundBurst && !shot.ArenaCast)
                {
                    DeliverShot(shot.Owner,2);
                }
                if (age < 0) continue;
                if (age == 0) StrikeBuildings(shot.TargetX,shot.TargetZ,shot.Owner,blast:!shot.GroundBurst);
                if (age==1) IgniteTimberCell(shot.TargetX,shot.TargetZ);
                StrikeVehicleWave(shot.TargetX,shot.TargetZ,shot.SourceX,shot.SourceZ,age);
                ApplyBlastWave(shot,Shaman,age);
                foreach (var unit in enemies) ApplyBlastWave(shot,unit,age);
                for (int j=0;j<ActiveBraveCount;j++) ApplyBlastWave(shot,braves[j],age);
                if (age == 2)
                {
                    foreach (var p in wildmen) ApplyBlastWave(shot,p.Body,age);
                    blastShots.RemoveAt(i);
                }
            }
            AdvanceBlastBodies();
        }

        private void AdvanceBlastBodies(bool windEjections=false)
        {
            for (int i = blastThrows.Count - 1; i >= 0; i--)
            {
                var body = blastThrows[i];
                if(body.GroundDrop || body.WindEjection!=windEjections || (windEjections && body.LaunchTurn==TickNumber)) continue;
                if (body.RetainsOrder && body.Unit.Boat!=null)
                {
                    // A close balloon can catch its approaching rider mid-throw.
                    // The deck supplies the rider's position from this turn on.
                    body.Unit.ClearAirMotion();
                    blastThrows.RemoveAt(i);
                    continue;
                }
                if (body.ReleaseTurn==TickNumber && body.PulseTurn==TickNumber && body.Unit.IsAlive)
                    body.ReleaseTurn=-1;
                if (body.ReleaseTurn>=0)
                {
                    // During the last turn before the soul appears, a later pulse
                    // can still move its starting position, even a full turn after landing.
                    if (body.ReleaseTurn==TickNumber && body.PulseTurn==TickNumber) AdvanceBlastBody(body);
                    if (body.ReleaseTurn<=TickNumber)
                    {
                        if (!body.Unit.IsAlive)
                        {
                            if (body.DeckEjection)
                                body.Unit.CollapseHeight=Math.Max(0,body.Altitude-TerrainSurface.SpellAltitude(world,body.Unit.X,body.Unit.Z));
                            body.Unit.ClearAirMotion();
                        }
                        blastThrows.RemoveAt(i);
                    }
                    continue;
                }
                bool moving=(body.Unit.IsAlive || body.CarriesCasualty) && AdvanceBlastBody(body);
                if (body.CarriesCasualty) DelayImpactDeparture(body.Unit,settled:!moving);
                if (!moving)
                {
                    if (!body.Unit.IsAlive) body.Unit.ClearAirMotion();
                    if (body.Unit.IsAlive && !body.Unit.IsDrowning)
                    {
                        if (body.SlopeFall && body.Unit.HasDestination) body.Unit.Plan(world,TickNumber);
                        else if (IsFourTribeMatch && body.RetainsOrder && !body.DeckEjection)
                        {
                            body.Unit.LastForcedStep=TickNumber;
                            if (!body.Unit.OrderSuspended) ReplanDisplacedOrder(body.Unit);
                        }
                    }
                    if (body.Death==FlightDeath.Blast || body.Unit.IsAlive && body.ShowBlastFlight &&
                        blastShots.Exists(s=>s.ImpactTurn==TickNumber || s.ImpactTurn==TickNumber-1))
                        body.ReleaseTurn=TickNumber+1;
                    else blastThrows.RemoveAt(i);
                }
            }
        }

        internal bool TryBlastFlightPose(SimUnit unit,float fraction,out (float x,float z,float altitude) pose)
        {
            pose = default;
            if (unit.LightningDraw>=0)
                foreach (var body in electrocuted)
                    if (body.Motion.Unit==unit && body.Launched)
                    {
                        pose=FlightPose(body.Motion,fraction);
                        return true;
                    }
            if (!unit.IsAirborne && !unit.GroundShoved) return false;
            foreach (var body in blastThrows)
            {
                if (body.Unit!=unit || !(body.ShowBlastFlight || body.SlopeFall || body.GroundDrop)) continue;
                pose=FlightPose(body,fraction);
                return true;
            }
            return false;
        }

        // During a wave the native sprite interpolates the ordinary step that follows the impulse.
        private static (float x,float z,float altitude) FlightPose(BlastThrow body,float fraction)
        {
            float remaining=1-fraction;
            return (body.Unit.X-body.SpeedX*remaining/512f,body.Unit.Z-body.SpeedZ*remaining/512f,
                body.Altitude-body.DrawStepY*remaining);
        }

        private static int Friction(int speed, int friction)
        {
            return Math.Sign(speed) * Math.Max(0, Math.Abs(speed) - friction);
        }

        private bool AdvanceBlastBody(BlastThrow body)
        {
            var unit = body.Unit;
            bool vehicleExit = body.WalkAfterLandingX >= 0;
            if (body.LandingFrom!=null) return AdvanceLandingStep(body);
            if (vehicleExit && body.BeachContact)
            {
                if (GridRoutes.WalkHeight(world,body.LandingBeachX,body.LandingBeachZ)>world.WaterHeight+1 &&
                    !world.Buildings.Contains(body.LandingBeachX,body.LandingBeachZ))
                {
                    unit.ClearAirMotion();
                    unit.WalkAshore(world,body.LandingBeachX,body.LandingBeachZ,body.WalkAfterLandingX,body.WalkAfterLandingZ);
                }
                else ContactGround(unit,TerrainSurface.SpellAltitude(world,unit.X,unit.Z),0,body.Attacker);
                return false;
            }
            if (vehicleExit && TickNumber == body.LaunchTurn) return true;
            if (body.ReleasedByPlayer) unit.AirDraw=40;
            bool pulse = body.PulseTurn == TickNumber;
            bool sliding = body.Sliding;
            if (sliding && unit.IsInsideHut) { unit.ClearAirMotion(); return false; }

            StepThrowAcrossGround(body,pulse);
            int ground = TerrainSurface.SpellAltitude(world, unit.X, unit.Z);
            int landingSpeed=StepThrowAltitude(body,ground,pulse);
            unit.AirHeight=body.Altitude-ground;
            if (sliding)
            {
                float speed=(float)Math.Sqrt(body.SpeedX*body.SpeedX+body.SpeedZ*body.SpeedZ);
                if (speed>0) { unit.FacingX=body.SpeedX/speed; unit.FacingZ=body.SpeedZ/speed; }
                // The last descent speed is retained on the ground. A faster drop
                // under the feet starts a second fall and can cause another landing.
                if (unit.AirHeight>0)
                {
                    body.Sliding=false;
                    body.FellFromSlide=true;
                    // This frame still faces and draws the ground recoil. The
                    // airborne flag and spin resume on the following turn.
                    unit.GroundShoved=true;
                    return true;
                }
                if (body.CarriesCasualty)
                {
                    unit.AirDraw=unit.Role==UnitRole.Shaman ? 584 : 296;
                    unit.GroundShoved=speed>BaseWalkingSpeed(unit.Role);
                }
                else
                {
                    if (ground<=world.WaterHeight && (!body.SlopeFall ||
                        speed<=BaseWalkingSpeed(unit.Role) && SlopeOnOpenWater(unit.X,unit.Z)))
                        ContactGround(unit,ground,0,body.Attacker);
                    unit.GroundShoved=unit.IsAlive && !unit.IsDrowning && speed>BaseWalkingSpeed(unit.Role);
                }
                return unit.GroundShoved;
            }

            if (body.FellFromSlide)
            {
                unit.GroundShoved=false;
                unit.IsAirborne=true;
            }
            bool shaman = unit.Role == UnitRole.Shaman;
            if (body.GroundedExit && shaman && TickNumber>body.LaunchTurn) unit.AirDraw=424;
            if (!vehicleExit && !body.FleeingExit && !body.GroundedExit)
            {
                SpinThrownFigure(unit);
                if (body.Death!=FlightDeath.Volley)
                    unit.AirDraw=TickNumber==body.LaunchTurn && !body.LightningWave && !body.DeckEjection || body.FellFromSlide ? (shaman ? 584 : 296) : (shaman ? 488 : 152);
                else if (unit.Role==UnitRole.Firewarrior && unit.FirewarriorDraw(body.LaunchTurn)>=0 && TickNumber>=body.LaunchTurn+2)
                    unit.AirDraw=152;
            }
            if (body.SlopeFall) body.FellFromSlide=false;
            if (unit.AirHeight > 0) return true;
            if (body.DragonFlame)
            {
                unit.ClearAirMotion();
                PersonLanded?.Invoke(unit.X,unit.Z,landingSpeed);
                DamagePerson(unit,unit.Life,dyingTurns:8,attacker:body.Attacker);
                return false;
            }

            if (vehicleExit && body.LandingBeachX>=0)
            {
                // The last jump frame is still drawn at water level, before the first wading step.
                body.BeachContact=true;
                return true;
            }
            if (body.ReleasedByPlayer && ground<=world.WaterHeight &&
                TerrainSurface.SpellAltitude(world,body.WalkAfterLandingX,body.WalkAfterLandingZ)>world.WaterHeight+1 &&
                !world.Buildings.Contains(body.WalkAfterLandingX,body.WalkAfterLandingZ))
            {
                // A released crew member can touch shallow water for a few strides on the way to shore.
                unit.ClearAirMotion();
                unit.WalkAshore(world,body.WalkAfterLandingX,body.WalkAfterLandingZ);
                return false;
            }
            if (body.CarriesCasualty)
            {
                body.Sliding=true;
                body.Altitude=ground;
                return true;
            }
            ContactGround(unit,ground,landingSpeed,body.Attacker,skidOnWater:body.SlopeFall);
            if (vehicleExit)
            {
                if (unit.IsAlive && !unit.IsDrowning) SetMoveGoal(unit,body.WalkAfterLandingX,body.WalkAfterLandingZ);
                return false;
            }
            if (body.FleeingExit || body.GroundedExit) { unit.ClearAirMotion(); return false; }
            body.Altitude = ground;
            body.Sliding = true;
            unit.GroundShoved=unit.IsAlive && !unit.IsDrowning && (body.SpeedX!=0 || body.SpeedZ!=0);
            return unit.GroundShoved;
        }

        private void StepThrowAcrossGround(BlastThrow body,bool pulse)
        {
            var unit=body.Unit;
            // A blast wave moves the person immediately, then ordinary person motion
            // runs in the same turn. Between waves there is only the ordinary step.
            int stepX = pulse ? body.SpeedX : 0;
            int stepZ = pulse ? body.SpeedZ : 0;
            if (body.Sliding)
            {
                float x=unit.X+stepX/512f,z=unit.Z+stepZ/512f;
                if (pulse)
                {
                    body.SpeedY=Math.Max(-512,body.SpeedY-32);
                    body.Altitude=Math.Max(TerrainSurface.SpellAltitude(world,x,z),body.Altitude+body.SpeedY);
                }
                var groundMotion=TerrainSurface.GroundRecoil(world,x,z,body.SpeedX,body.SpeedZ);
                // A slipping walker loses 72 speed on open water, but keeps the normal
                // 28 drag over a flat wet shore triangle and can reach dry ground beyond it.
                int drag=body.SlopeFall && SlopeOnOpenWater(x,z) ? 72 : groundMotion.friction;
                body.SpeedX=SlidingSpeed(body.SpeedX,groundMotion.x,drag);
                body.SpeedZ=SlidingSpeed(body.SpeedZ,groundMotion.z,drag);
            }
            else
            {
                body.SpeedX=Friction(body.SpeedX,2);
                body.SpeedZ=Friction(body.SpeedZ,2);
            }
            unit.X = GridRoutes.Wrap(unit.X + (stepX + body.SpeedX) / 512f, world.Size);
            unit.Z = GridRoutes.Wrap(unit.Z + (stepZ + body.SpeedZ) / 512f, world.Size);
        }

        private static int StepThrowAltitude(BlastThrow body,int ground,bool pulse)
        {
            int previous=body.Altitude;
            if (!body.Sliding) body.SpeedY=Math.Max(-512,body.SpeedY-32);
            int landingSpeed=body.SpeedY;
            body.Altitude=Math.Max(ground,previous+landingSpeed*(pulse && !body.Sliding ? 2 : 1));
            if (!body.Sliding && pulse) body.SpeedY=Math.Max(-512,body.SpeedY-32);
            body.DrawStepY=body.Sliding || body.Altitude==ground ? body.Altitude-previous : body.SpeedY;
            return landingSpeed;
        }

        // EE's thrown state ends when the person's horizontal speed reaches
        // that model's base walking speed from ThingMoveInfo.
        private static int BaseWalkingSpeed(UnitRole role) => role switch
        {
            UnitRole.Brave => 70,
            UnitRole.Warrior => 59,
            UnitRole.Preacher or UnitRole.Shaman => 58,
            UnitRole.Spy => 66,
            UnitRole.Firewarrior => 55,
            _ => 40
        };

        private static bool InsideFirstBlastWave(int dx, int dz)
        {
            // The iterator stops before the final cell at relative (-1,+2).
            return Math.Abs(dx) <= 2 && Math.Abs(dz) <= 2 && !(dx == -1 && dz == 2);
        }

        private void ApplyBlastWave(BlastShot shot,SimUnit unit,int age)
        {
            bool enemy=unit.Role!=UnitRole.Wildman && !Allied(unit.Tribe,shot.Owner);
            if (unit.Role==UnitRole.Shaman && (shot.ArenaCast || !enemy)) return;
            bool directHostile = ApplyExplosionWave(shot.TargetX,shot.TargetZ,shot.SourceX,shot.SourceZ,unit,age,enemy,shot.Owner,shot.GroundBurst ? ExplosionSource.Other : ExplosionSource.Shaman);
            if (directHostile && !shot.GroundBurst) BlastScorched?.Invoke(unit);
        }

        private bool ApplyExplosionWave(float x,float z,float sourceX,float sourceZ,SimUnit unit,int age,bool enemy,Tribe attacker,ExplosionSource source=ExplosionSource.Other)
        {
            bool shamanBlast=source==ExplosionSource.Shaman;
            if (unit.IsShielded || unit.IsInsideHut || (!enemy && age != 2)) return false;
            // A new wave can still reach a person who died on the preceding pulse.
            // Once their recoil has ended, the spell cannot pick the soul back up.
            BlastThrow casualty=null;
            if (!unit.IsAlive)
            {
                if (!shamanBlast) return false;
                casualty=blastThrows.Find(b=>b.Unit==unit && b.Death==FlightDeath.Blast);
                if (casualty==null) return false;
            }
            int size = world.Size;
            int cellX = (int)GridRoutes.Delta(GridRoutes.Nearest(x, size), GridRoutes.Nearest(unit.X, size), size);
            int cellZ = (int)GridRoutes.Delta(GridRoutes.Nearest(z, size), GridRoutes.Nearest(unit.Z, size), size);
            if (age == 0 ? !InsideFirstBlastWave(cellX, cellZ) : !InsideBlastWave((Math.Abs(cellX), Math.Abs(cellZ)), age))
                return false;
            // Direct contact doubles the impulse on the first hostile wave. Allies
            // feel a single wave, two turns later, including its direct-contact bonus.
            bool direct = cellX == 0 && cellZ == 0 && (!enemy || age == 0 || unit.Boat!=null || casualty?.DeckEjection==true);
            bool scorched = unit.IsAlive && enemy && direct && unit.Boat == null;
            int hits = direct ? 2 : 1;
            if (shamanBlast && unit.Boat!=null && enemy && unit.Life<=hits*50 && !unit.IsGhost && unit.Role!=UnitRole.Wildman)
            {
                int remainingHits=hits-(unit.Life+49)/50;
                var boat=unit.Boat;
                ApplyBlow(unit,hits*50,attacker);
                var body=ReleaseImpactPassenger(unit,boat);
                body.Death=FlightDeath.Blast;
                body.Attacker=attacker;
                body.ShowBlastFlight=true;
                if (remainingHits>0) PushFromExplosion(x,z,sourceX,sourceZ,unit,remainingHits,attacker,ExplosionSource.Shaman);
                else
                {
                    // The last 50-point contact killed the rider. They make one
                    // ordinary exit step and produce their soul the following turn.
                    AdvanceBlastBody(body);
                    float exitHeight=unit.AirHeight;
                    unit.ClearAirMotion();
                    unit.AirHeight=exitHeight;
                    body.ReleaseTurn=TickNumber+1;
                }
                return false;
            }
            PushFromExplosion(x,z,sourceX,sourceZ,unit,hits,attacker,source);
            if (enemy && unit.IsAlive)
            {
                ApplyBlow(unit, hits * 50, attacker);
                if (shamanBlast && !unit.IsAlive) CarryBlastCasualty(unit);
            }
            return scorched;
        }

        private BlastThrow ReleaseImpactPassenger(SimUnit person,SimBoat deck)
        {
            LeaveStruckVehicle(person);
            int altitude=TerrainSurface.SpellAltitude(world,deck.X,deck.Z)+(int)deck.PassengerHeight;
            var body=new BlastThrow{
                Unit=person,LaunchTurn=TickNumber,PulseTurn=-1,DeckEjection=true,Altitude=altitude,
                SpeedX=(int)Math.Round(deck.FacingX*160),SpeedZ=(int)Math.Round(deck.FacingZ*160),SpeedY=60
            };
            blastThrows.Add(body);
            person.AirHeight=altitude-TerrainSurface.SpellAltitude(world,person.X,person.Z);
            return body;
        }

        private void CarryBlastCasualty(SimUnit person)
        {
            if (person.IsGhost || person.Role==UnitRole.Wildman) return;
            var motion=blastThrows.Find(b=>b.Unit==person && b.ShowBlastFlight);
            if (motion!=null) motion.Death=FlightDeath.Blast;
        }

        private void PushFromExplosion(float x,float z,float sourceX,float sourceZ,SimUnit unit,int hits,Tribe attacker,ExplosionSource source)
        {
            var (dx,dz,distance)=ExplosionOffset(unit,x,z,sourceX,sourceZ,source is ExplosionSource.Shaman or ExplosionSource.Lightning);
            if (distance<1280 && unit.Boat==null)
            {
                ImpulseBlastBody(unit, dx, dz, distance, hits, attacker,source);
            }
            else if (unit.IsAirborne && unit.Boat==null)
            {
                // A wave reaching an already moving body still advances it a second
                // time even when the radial force at that distance has fallen to zero.
                var moving=blastThrows.Find(body=>body.Unit==unit);
                if (moving!=null) moving.PulseTurn=TickNumber;
            }
        }

        private (int dx,int dz,int distance) ExplosionOffset(SimUnit unit,float x,float z,float sourceX,float sourceZ,bool shamanBlast=false)
        {
            int dx=(int)Math.Round(GridRoutes.Delta(x,unit.X,world.Size)*512);
            int dz=(int)Math.Round(GridRoutes.Delta(z,unit.Z,world.Size)*512);
            int distance=(int)Math.Sqrt((double)dx*dx+(double)dz*dz);
            if (dx==0 && dz==0)
            {
                // At the exact centre, positive self-powered speed selects the
                // walker's heading. An idle body uses the incoming projectile.
                if (shamanBlast && unit.RunningPace>0)
                {
                    dx=(int)Math.Round(unit.FacingX*512);
                    dz=(int)Math.Round(unit.FacingZ*512);
                }
                else
                {
                    dx=(int)Math.Round(GridRoutes.Delta(sourceX,unit.X,world.Size)*512);
                    dz=(int)Math.Round(GridRoutes.Delta(sourceZ,unit.Z,world.Size)*512);
                }
                if (dx==0 && dz==0) dz=1;
            }
            return (dx,dz,distance);
        }

        private void ImpulseBlastBody(SimUnit unit, int dx, int dz, int distance, int hits, Tribe attacker,ExplosionSource source)
        {
            bool showFlight=source is ExplosionSource.Shaman or ExplosionSource.Lightning;
            bool retainOrder=showFlight || source==ExplosionSource.Firestorm && ResumeAfterPanic;
            var body = blastThrows.Find(motion => motion.Unit == unit);
            bool interruptWalk=body==null || body.SlopeFall || body.GroundDrop;
            if (body == null)
            {
                // A Blast can take over an ongoing melee shove, preserving altitude.
                InterruptMeleePush(unit);
                body = new BlastThrow { Unit = unit, LaunchTurn = TickNumber,
                    Altitude = TerrainSurface.SpellAltitude(world, unit.X, unit.Z) + (int)unit.AirHeight };
                if (showFlight && !unit.IsAirborne)
                {
                    body.SpeedX=unit.GroundVelocityX;
                    body.SpeedZ=unit.GroundVelocityZ;
                }
                blastThrows.Add(body);
            }
            if (interruptWalk)
            {
                body.SlopeFall=false;
                body.GroundDrop=false;
                unit.FallingWithGround=false;
                body.LaunchTurn=TickNumber;
                if (IsFourTribeMatch && retainOrder && KeepsDisplacedOrder(unit))
                {
                    unit.TribalFight?.Leave(unit);
                    if (unit.InCombat) EndMelee(unit);
                    SuspendDisplacedOrder(unit);
                }
                else
                {
                    ClearCurrentOrder(unit,preservePatrol:true);
                    unit.Stop();
                }
                BlastThrowStarted?.Invoke(unit);
            }
            body.ShowBlastFlight = showFlight;
            body.LightningWave = source==ExplosionSource.Lightning;
            body.RetainsOrder = retainOrder;
            body.Attacker = attacker;
            body.ClearVehicleExit();
            body.FellFromSlide=false;
            unit.GroundShoved=false;
            unit.IsAirborne = true;
            AddBlastVelocity(body,dx,dz,distance,hits);
            if (body.Sliding)
            {
                float x=unit.X+body.SpeedX/512f, z=unit.Z+body.SpeedZ/512f;
                body.Sliding=body.Altitude+body.SpeedY-32<=TerrainSurface.SpellAltitude(world,x,z);
            }
            if (body.Sliding)
            {
                unit.IsAirborne=false;
                unit.AirDraw=-1;
            }
            else if (unit.GroundContactTurn >= 0 && unit.LandingDamage == 0) unit.GroundContactTurn = -1;
        }

        // Original ordinary commands remain assigned while the body tumbles. The
        // landing cell decides the new approach to the same person, roof or door.
        private bool KeepsDisplacedOrder(SimUnit unit) =>
            unit.HasAttackOrder || GroundMarch(unit).HasValue || unit.InterruptedMarch.HasValue ||
            unit.GuardedShaman!=null || unit.GuardStation!=null || unit.Patrol!=null || unit.CommandList?.Current.Guard==true ||
            unit.BoardingBoat!=null || HasWorshipOrder(unit) || unit.HasDestination && (unit.HutOrder!=null || unit.ManualTimber) ||
            unit.Residence!=null && !unit.Sheltered && unit.Source==null && unit.WoodCarrying==0;

        private void SuspendDisplacedOrder(SimUnit unit)
        {
            unit.ResetRunningPace();
            if (unit.BuildingTarget!=null)
            {
                unit.AtBuilding=unit.HittingBuilding=false;
                unit.FirstRoofStrike=-1;
            }
            // A house or dock collector works outside while retaining a
            // bed. Keep the reserved tree or the load through the throw.
            if (unit.Residence!=null && !unit.Sheltered && unit.Source==null && unit.WoodCarrying==0)
                Work(unit,HutWorkAction.WalkToBuild);
        }

        private void ReplanDisplacedOrder(SimUnit unit)
        {
            if (unit.BuildingTarget is {} wall && !wall.Destroyed)
            {
                unit.Stop();
                OrderWallApproach(unit,wall);
            }
            else if (unit.Residence!=null && !unit.Sheltered && unit.WorkAction==HutWorkAction.WalkToBuild)
            {
                unit.Stop();
                SetMoveGoal(unit,unit.HutOrder.ApproachX,unit.HutOrder.ApproachZ);
            }
            else if (unit.HasDestination) unit.Plan(world,TickNumber);
        }

        private void AddBlastVelocity(BlastThrow body,int dx,int dz,int distance,int hits)
        {
            var unit=body.Unit;
            // Both strength components diminish across a 1,280-unit radius.
            // The original samples the slope 32 raw units along the throw heading.
            int horizontal = 140 * (1280 - distance) / 1280;
            int vertical = 98 * (1280 - distance) / 1280;
            if (horizontal>0) horizontal=SlopeAdjustedImpulse(unit,dx,dz,horizontal);
            // Each axis saturates separately, so diagonal throws can outtravel axial ones.
            var impulse = dx == 0 && dz == 0 ? (x: 0, z: 0) :
                LandBridgeFlight.OffsetInDirection(dx, dz, horizontal);
            body.SpeedX = Math.Max(-192, Math.Min(192, body.SpeedX + impulse.x * hits));
            body.SpeedZ = Math.Max(-192, Math.Min(192, body.SpeedZ + impulse.z * hits));
            body.SpeedY = Math.Min(512, body.SpeedY + vertical * hits);
            body.PulseTurn = TickNumber;
        }

        private int SlopeAdjustedImpulse(SimUnit person,int dx,int dz,int strength)
        {
            var ahead=LandBridgeFlight.OffsetInDirection(dx,dz,32);
            int ground=TerrainSurface.SpellAltitude(world,person.X,person.Z);
            int drop=ground-TerrainSurface.SpellAltitude(world,person.X+ahead.x/512f,person.Z+ahead.z/512f);
            int adjustment=strength*Math.Max(1,Math.Min(16,Math.Abs(drop)))/16;
            return Math.Max(3,strength+(drop<0 ? -adjustment : adjustment));
        }

        private void ClearBlast()
        {
            foreach (var unit in enemies) unit.ClearAirMotion();
            foreach (var unit in braves) unit.ClearAirMotion();
            Shaman.ClearAirMotion();
            pushes.Clear();
            blastThrows.Clear();
            blastShots.Clear();
            lastBlast = null;
            BlastCharges = 0;
            Book.Reserved[2] = 0;
        }
    }
}
