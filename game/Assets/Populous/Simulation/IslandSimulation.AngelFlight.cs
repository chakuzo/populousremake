using System;

namespace PopulousRemake
{
    internal sealed class DragonBreath
    {
        internal readonly AngelFlame[] Breath=new AngelFlame[12];
        internal int FlameCount,Start=-100;
        internal SimUnit Prey { get; private set; }
        internal void Ignite(int turn,SimUnit prey=null)
        {
            Prey=prey;
            Start=turn;
            FlameCount=0;
        }
        internal void Advance(SummonedAngel dragon,int turn)
        {
            int age=turn-Start;
            if (age<0 || age>=Breath.Length) return;
            Breath[FlameCount++]=new AngelFlame(dragon,turn);
        }
    }

    internal readonly struct AngelFlame
    {
        internal readonly int Born,StepX,StepZ,StepY;
        internal readonly float X,Z,Altitude;

        internal AngelFlame(SummonedAngel angel,int turn)
        {
            Born=turn;
            var mouth=LandBridgeFlight.OffsetAtAngle(angel.Facing,526);
            X=angel.X+mouth.x/512f;
            Z=angel.Z+mouth.z/512f;
            Altitude=angel.Altitude+24;
            var step=LandBridgeFlight.OffsetAtAngle(angel.Facing,201);
            StepX=step.x;
            StepZ=step.z;
            StepY=angel.Hunt.Current==AngelHunt.Phase.Recover ? 34 : 4;
        }
    }

    public sealed partial class IslandSimulation
    {
        private static int TurnAngelTowards(int current,int target,int step)
        {
            int delta=((target-current+1024)&2047)-1024;
            return (current+Math.Clamp(delta,-step,step))&2047;
        }

        private int Bearing(SummonedAngel dragon,float x,float z)
        {
            int dx=(int)Math.Round(GridRoutes.Delta(dragon.X,x,world.Size)*4096);
            int dz=(int)Math.Round(GridRoutes.Delta(dragon.Z,z,world.Size)*4096);
            return dx==0 && dz==0 ? dragon.Facing : LandBridgeFlight.Heading(dx,dz);
        }

        private void FlyAngelAtAngle(SummonedAngel angel,int angle,int speed,int turning)
        {
            angle&=2047;
            var heading=LandBridgeFlight.OffsetAtAngle(angle,16384);
            var step=LandBridgeFlight.OffsetAtAngle(angle,speed);
            angel.TravelAngle=angle;
            angel.HeadingX=heading.x/16384f;
            angel.HeadingZ=heading.z/16384f;
            angel.X=GridRoutes.Wrap(angel.X+step.x/512f,world.Size);
            angel.Z=GridRoutes.Wrap(angel.Z+step.z/512f,world.Size);
            if (turning>0) angel.Facing=TurnAngelTowards(angel.Facing,angle,turning);
        }

        private static float EaseFlight(float t)
        {
            t=Math.Clamp(t,0f,1f);
            return t*t*(3-2*t);
        }

        private float Below(SummonedAngel dragon) =>
            Math.Max(world.WaterHeight,TerrainSurface.SpellAltitude(world,dragon.X,dragon.Z));

        private void RaiseFlight(SummonedAngel dragon,float target,float step=48)
        {
            dragon.Altitude=Math.Max(Below(dragon)+135,dragon.Altitude+Math.Clamp(target-dragon.Altitude,-step,step));
        }
    }
}
