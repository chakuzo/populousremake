using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal Tribe? LandingAttacker;
        internal bool GroundShoved;
        internal int GroundVelocityX,GroundVelocityZ;

        internal void RecordGroundStep(float dx,float dz)
        {
            if (dx==0 && dz==0) return;
            GroundVelocityX=(int)Math.Round(dx*512);
            GroundVelocityZ=(int)Math.Round(dz*512);
        }
        internal bool IsAirborne { get; set; }
        internal float AirHeight { get; set; }
        internal int AirDraw { get; set; } = -1;
        internal int GroundContactTurn = -1, LandingDamage;

        internal void ClearAirMotion()
        {
            GroundShoved = false;
            FallingWithGround=false;
            IsAirborne = false;
            AirHeight = 0;
            AirDraw = -1;
            GroundContactTurn = -1;
            LandingDamage = 0;
            LandingAttacker = null;
        }
    }

    public sealed partial class IslandSimulation
    {
        // TURN_PUSH is disabled in the measured campaign guard fight. The custom
        // skirmish uses the ordinary pushing-enabled opening from the native duel.
        private sealed class MeleePush
        {
            internal SimUnit Attacker, Victim;
            internal int Contact, Altitude, SpeedY;
            internal float StepX, StepZ;
            internal int SlideX, SlideZ;
            internal bool Falling, Sliding, Launched, Opening;
        }

        private readonly List<MeleePush> pushes = new List<MeleePush>();
        internal event Action<float,float,int> PersonLanded;

        private void InterruptMeleePush(SimUnit victim)
        {
            pushes.RemoveAll(push => push.Victim == victim);
            victim.GroundShoved = false;
        }

        private void AdvancePushes()
        {
            for (int i = pushes.Count - 1; i >= 0; i--)
            {
                var push = pushes[i];
                var victim = push.Victim;
                if (!victim.IsAlive || (!push.Falling && victim.IsAirborne) ||
                    (!push.Falling && !push.Sliding && (!push.Attacker.IsAlive || push.Attacker.AttackTarget != victim)))
                {
                    if (push.Falling && !victim.IsAlive) victim.ClearAirMotion();
                    victim.GroundShoved = false;
                    pushes.RemoveAt(i);
                    continue;
                }
                if (TickNumber < push.Contact) continue;
                var grade = push.Falling ? (x:0,z:0,friction:0) :
                    TerrainSurface.GroundRecoil(world,victim.X,victim.Z,push.SlideX,push.SlideZ);
                int walkSpeed=BaseWalkingSpeed(victim.Role);
                bool shaman=victim.Role==UnitRole.Shaman;
                if (push.Sliding)
                {
                    if (push.SlideX * push.SlideX + push.SlideZ * push.SlideZ <= walkSpeed*walkSpeed)
                    {
                        victim.GroundShoved = false;
                        victim.AirDraw=-1;
                        pushes.RemoveAt(i);
                        continue;
                    }
                    push.SlideX = SlidingSpeed(push.SlideX, grade.x,grade.friction);
                    push.SlideZ = SlidingSpeed(push.SlideZ, grade.z,grade.friction);
                    push.StepX = push.SlideX / 512f;
                    push.StepZ = push.SlideZ / 512f;
                }
                else if (!push.Launched)
                {
                    push.Launched = true;
                    victim.SwingTarget=null;
                    victim.InCombat=false;
                    victim.CombatAction=CombatAction.Pushed;
                    victim.CombatActionTurn=TickNumber;
                    victim.PoseEnds=TickNumber+(push.Opening ? 5 : 4);
                    victim.ContactAfter=victim.PoseEnds;
                    victim.NextStrike=Math.Max(victim.NextStrike,victim.PoseEnds+1);
                    Face(victim,push.Attacker.X,push.Attacker.Z);
                    int kickX = (int)Math.Round(push.StepX * 512);
                    int kickZ = (int)Math.Round(push.StepZ * 512);
                    kickX = Math.Max(-384, Math.Min(384, kickX + 2 * grade.x));
                    kickZ = Math.Max(-384, Math.Min(384, kickZ + 2 * grade.z));
                    push.StepX = kickX / 512f;
                    push.StepZ = kickZ / 512f;
                    push.SlideX = Friction(kickX,grade.friction) / 2;
                    push.SlideZ = Friction(kickZ,grade.friction) / 2;
                    if (grade.x != 0 || grade.z != 0) push.SpeedY = -32;
                }
                victim.GroundVelocityX=push.SlideX;
                victim.GroundVelocityZ=push.SlideZ;
                if (!push.Falling)
                {
                    push.Altitude = TerrainSurface.SpellAltitude(world, victim.X, victim.Z);
                    if (!push.Sliding)
                    {
                        foreach (var ally in braves) ReleasePushedContact(ally, victim);
                        ReleasePushedContact(Shaman, victim);
                        foreach (var enemy in enemies) ReleasePushedContact(enemy, victim);
                    }
                }
                if (push.Falling) SpinThrownFigure(victim);
                float x = GridRoutes.Wrap(victim.X + push.StepX, world.Size);
                float z = GridRoutes.Wrap(victim.Z + push.StepZ, world.Size);
                // Do not strand a pushed fighter inside an inaccessible building plot.
                if (!world.Buildings.Contains(GridRoutes.Nearest(x, world.Size), GridRoutes.Nearest(z, world.Size)))
                {
                    victim.X = x;
                    victim.Z = z;
                }
                else
                {
                    // A wall absorbs the horizontal impact. Keeping velocity
                    // against the wall lets a downhill slope accelerate a
                    // stationary victim forever and blocks the whole fight.
                    push.StepX=push.StepZ=0;
                    push.SlideX=push.SlideZ=0;
                    victim.GroundVelocityX=victim.GroundVelocityZ=0;
                }
                int ground = TerrainSurface.SpellAltitude(world, victim.X, victim.Z);
                if (!push.Sliding) push.SpeedY = Math.Max(-512, push.SpeedY - 32);
                push.Altitude += push.SpeedY;
                bool release=TickNumber==push.Contact;
                int releaseDraw=push.Opening ? (shaman ? 424 : 128) : 112;
                int fallDraw=shaman ? 488 : 152;
                if (push.Altitude <= ground)
                {
                    if (push.Falling || ground <= world.WaterHeight)
                        ContactGround(victim, ground, push.SpeedY, push.Attacker.Tribe);
                    if (ground > world.WaterHeight)
                    {
                        if (push.Falling)
                        {
                            push.SlideX = (int)Math.Round(push.StepX * 512);
                            push.SlideZ = (int)Math.Round(push.StepZ * 512);
                            victim.IsAirborne = false;
                            // EE still draws the airborne pose at the instant of contact.
                            victim.AirDraw=fallDraw;
                            push.Falling = false;
                        }
                        else if (release)
                        {
                            bool stopping=push.SlideX*push.SlideX+push.SlideZ*push.SlideZ<=walkSpeed*walkSpeed;
                            victim.AirDraw=!push.Opening && stopping ? 48 : releaseDraw;
                        }
                        else victim.AirDraw=push.SlideX*push.SlideX+push.SlideZ*push.SlideZ<=walkSpeed*walkSpeed ?
                            (shaman ? 424 : 48) : (shaman ? 584 : 296);
                        push.Sliding = victim.GroundShoved = true;
                    }
                    else
                    {
                        victim.GroundShoved = false;
                        pushes.RemoveAt(i);
                    }
                    continue;
                }
                push.Sliding = victim.GroundShoved = false;
                // The release frame contains both the initial impulse and ordinary
                // movement. Later airborne frames lose two raw units per axis.
                int sx=(int)Math.Round(push.StepX*512),sz=(int)Math.Round(push.StepZ*512);
                if (release)
                {
                    sx=Friction(sx,2)/2;
                    sz=Friction(sz,2)/2;
                }
                push.StepX=Friction(sx,2)/512f;
                push.StepZ=Friction(sz,2)/512f;
                push.Falling = true;
                victim.IsAirborne = true;
                victim.AirHeight = push.Altitude - ground;
                victim.AirDraw=release ? releaseDraw : fallDraw;
            }
        }

        private static int SlidingSpeed(int velocity,int downhill,int friction=28) =>
            Math.Max(-192, Math.Min(192, Friction(velocity+downhill,friction)));

        private static void SpinThrownFigure(SimUnit unit)
        {
            const double spin=147*Math.PI/1024;
            float x=unit.FacingX;
            unit.FacingX=x*(float)Math.Cos(spin)+unit.FacingZ*(float)Math.Sin(spin);
            unit.FacingZ=unit.FacingZ*(float)Math.Cos(spin)-x*(float)Math.Sin(spin);
        }

        private void ReleasePushedContact(SimUnit ally, SimUnit victim)
        {
            if (!ally.InCombat || ally.AttackTarget != victim) return;
            // Let the original attack frames and sound finish before closing again.
            ally.InCombat = false;
            ally.ContactAfter = Math.Max(ally.PoseEnds + 1, TickNumber + 1);
            ally.Stop();
        }

        // On steep Inferno faces even a rejected navigation order can start a physical step.
        // The current order is retained while the follower falls clear of the starting cell.
        private void TryFailedSlopeStep(SimUnit person)
        {
            if (!person.IsAlive || person.IsAirborne || person.GroundShoved || person.IsDrowning || person.IsInsideHut ||
                person.Boat!=null || person.InCombat || person.Imprisoned || person.AngelCarrier!=null ||
                world is not ICellNavigation map || !map.UsesCellHeights) return;
            int subX=(int)Math.Floor((person.X-TerrainSurface.VertexOffset)*2);
            int subZ=(int)Math.Floor((person.Z-TerrainSurface.VertexOffset)*2);
            if (TerrainSurface.WalkDirectionMask(world,subX,subZ)==255) return;
            var ground=TerrainSurface.GroundRecoil(world,person.X,person.Z,person.GroundVelocityX,person.GroundVelocityZ);
            if (ground.friction!=0 || (ground.x==0 && ground.z==0)) return;
            var stride=person.FailedStride(world);
            blastThrows.Add(new BlastThrow{
                Unit=person,LaunchTurn=TickNumber+1,PulseTurn=-1,Altitude=TerrainSurface.SpellAltitude(world,person.X,person.Z),
                SpeedX=stride.x,SpeedZ=stride.z,Sliding=true,SlopeFall=true
            });
        }

        private bool SlopeOnOpenWater(float x,float z) =>
            !((ICellNavigation)world).WalkCell(GridRoutes.Nearest(x,world.Size),GridRoutes.Nearest(z,world.Size)).HasLand;

        private void ContactGround(SimUnit unit, int ground, int speedY, Tribe? attacker,bool skidOnWater=false)
        {
            unit.AirHeight = 0;
            if (ground <= world.WaterHeight && !skidOnWater)
            {
                unit.ClearAirMotion();
                StartDrowning(unit,attacker);
                return;
            }
            // Airborne EE 4752 Braves landed at -199 without losing life. At -200
            // the engine deducted 700 on the turn after ground contact (plus recovery).
            if (speedY < 0) PersonLanded?.Invoke(unit.X, unit.Z, ground);
            unit.GroundContactTurn = TickNumber;
            unit.LandingAttacker = attacker;
            unit.LandingDamage = speedY <= -200 ? 700 : 0;
        }
    }
}
