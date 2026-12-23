using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class LightningStrike
    {
        internal readonly Tribe Owner;
        internal readonly bool ArenaCast;
        internal const float DirectRadius=1.25f;
        internal Tribe? LastStruckTribe;
        internal long LastStruckOrder;
        internal int StruckTribes;
        internal bool LostRoofImpulse;
        public readonly int StartTurn;
        public readonly float SourceX, SourceZ;
        public float TargetX, TargetZ;
        internal SummonedAngel Quarry;
        public float CloudX { get; private set; }
        public float CloudZ { get; private set; }
        public int TargetAltitude;
        public int CloudAltitude { get; private set; }
        public readonly LandBridgeFlight Flight;
        public int CloudTurn => StartTurn + Flight.ReleaseTurn + 1;
        public int ImpactTurn => CloudTurn + 1;

        internal LightningStrike(IPlayfield world, int turn, float x, float z, float dx, float dz, Tribe owner=Tribe.Blue,bool arenaCast=false,SimUnit caster=null)
        {
            Owner=owner;
            ArenaCast=arenaCast;
            StartTurn = turn;
            SourceX = x;
            SourceZ = z;
            int rawX = (int)Math.Round(dx * 512), rawZ = (int)Math.Round(dz * 512);
            TargetX = x + rawX / 512f;
            TargetZ = z + rawZ / 512f;
            AimCloud(world,rawX,rawZ);
            // Ordinary player commands supply the clicked ground altitude. The rising shot
            // and subsequent cloud can therefore use two different heights on the same cast.
            TargetAltitude = TerrainSurface.SpellAltitude(world, TargetX, TargetZ);
            int flightAltitude = TargetAltitude + 1024;
            Flight = caster==null ? new LandBridgeFlight(x,z,CloudX-x,CloudZ-z,
                TerrainSurface.SpellAltitude(world,x,z),flightAltitude) :
                new LandBridgeFlight(world,caster,CloudX,CloudZ,flightAltitude);
        }

        internal void ReleaseFrom(IPlayfield world,SimUnit caster)
        {
            int dx=(int)Math.Round(GridRoutes.Delta(caster.X,TargetX,world.Size)*512);
            int dz=(int)Math.Round(GridRoutes.Delta(caster.Z,TargetZ,world.Size)*512);
            AimCloud(world,dx,dz);
            Flight.AimFrom(world,caster,CloudX,CloudZ);
        }

        private void AimCloud(IPlayfield world,int rawX,int rawZ)
        {
            // EE places the airborne origin three cells back from the target, even on short shots.
            var offset = LandBridgeFlight.OffsetInDirection(-rawX, -rawZ, 1536);
            CloudX = TargetX + offset.x / 512f;
            CloudZ = TargetZ + offset.z / 512f;
            CloudAltitude = TerrainSurface.SpellAltitude(world, CloudX, CloudZ) + 1024;
        }
    }

    public sealed partial class IslandSimulation
    {
        // EE 4752's effective range multipliers at altitude intervals of 128. The native
        // function holds the final value from 896 upwards and interpolates with integer division.
        private static readonly int[] SpellRangeSteps = { 204, 230, 256, 281, 307, 332, 358, 384 };
        private int? lightningStart { get=>Book.Lightning; set=>Book.Lightning=value; }
        private readonly List<LightningStrike> pendingLightning = new List<LightningStrike>();
        public bool IsLightningCasting => lightningStart.HasValue && TickNumber - lightningStart.Value < CastingTurns;
        internal float LightningAnimationProgress => IsLightningCasting ?
            (TickNumber - lightningStart.Value) / (float)CastingTurns : 0;

        // Replaying a saved match reconstructs the brief ground fire after the airborne spell expires.
        private readonly List<LightningStrike> recentStrikes = new();
        internal IReadOnlyList<LightningStrike> RecentStrikes => recentStrikes;
        internal event Action<LightningStrike> LightningStarted;
        public event Action<float, float> LightningImpact;

        internal float LandBridgeRange => CurrentSpellRange(20);
        internal float LightningRange => CurrentSpellRange(24);

        internal float CurrentSpellRange(int rangeFactor) => CurrentSpellRange(rangeFactor, Leader);

        private float CurrentSpellRange(int rangeFactor, SimUnit caster) =>
            SpellRangeAtAltitude(rangeFactor, TerrainSurface.CasterAltitude(world,caster), caster.InGuardTower);

        private float SpellRangeAt(int rangeFactor,float x,float z) =>
            SpellRangeAtAltitude(rangeFactor,TerrainSurface.SpellAltitude(world,x,z),false);

        private static float SpellRangeAtAltitude(int rangeFactor,int altitude,bool inTower)
        {
            altitude = Math.Max(0, Math.Min(896, altitude));
            int section = Math.Min(altitude / 128, SpellRangeSteps.Length - 2);
            int fraction = altitude - section * 128;
            int factor = SpellRangeSteps[section] + fraction * (SpellRangeSteps[section + 1] - SpellRangeSteps[section]) / 128;
            int worldRange=rangeFactor*factor;
            if (inTower) worldRange=worldRange*4/3;
            return worldRange/512f;
        }

        public CastTarget CheckLightningTarget(float targetX, float targetZ)
        {
            if (SkirmishEnded || !Leader.IsAlive || Leader.CannotCastFromBody || LightningCharges <= Book.Reserved[3] || IsShamanCasting) return CastTarget.Blocked;
            float dx = GridRoutes.Delta(Leader.X, targetX, world.Size);
            float dz = GridRoutes.Delta(Leader.Z, targetZ, world.Size);
            float d2 = dx * dx + dz * dz;
            if (float.IsNaN(d2)) return CastTarget.Blocked;
            float radius = LightningRange;
            return d2 <= radius * radius ? CastTarget.Available : CastTarget.OutOfRange;
        }

        public bool CastLightning(float targetX,float targetZ)=>AimLightning(targetX,targetZ,null);

        private bool AimLightning(float targetX,float targetZ,SummonedAngel dragon)
        {
            if (CheckLightningTarget(targetX, targetZ) != CastTarget.Available) return false;
            lightningStart=TickNumber;
            Book.Reserved[3]++;
            BeginLightning(Leader,targetX,targetZ,quarry:dragon);
            return true;
        }

        private void BeginLightning(SimUnit caster,float x,float z,bool arenaCast=false,SummonedAngel quarry=null)
        {
            BeginMobileCast(caster,x,z);
            var strike=new LightningStrike(world,TickNumber,caster.X,caster.Z,
                GridRoutes.Delta(caster.X,x,world.Size),GridRoutes.Delta(caster.Z,z,world.Size),caster.Tribe,arenaCast,caster);
            if(caster.Boat!=null || caster.InGuardTower) ScheduleDeckRelease(caster,()=>strike.ReleaseFrom(world,caster));
            if (!arenaCast) strike.Quarry=quarry;
            pendingLightning.Add(strike);
            if(!arenaCast)ReportCast(caster,3,x,z);
            LightningStarted?.Invoke(strike);
        }

        private void AdvanceLightning()
        {
            while (recentStrikes.Count > 0 && TickNumber - recentStrikes[0].ImpactTurn > 30) recentStrikes.RemoveAt(0);
            AdvanceElectrocutedPeople();
            for (int i = pendingLightning.Count - 1; i >= 0; i--)
            {
                var strike = pendingLightning[i];
                if (!strike.ArenaCast && TickNumber == strike.CloudTurn - 1)
                {
                    DeliverShot(strike.Owner,3);
                }
                if (strike.Quarry is {Alive:true} dragon && TickNumber<=strike.ImpactTurn)
                {
                    strike.TargetX=dragon.X; strike.TargetZ=dragon.Z;
                    strike.TargetAltitude=(int)dragon.Altitude;
                }
                if (TickNumber == strike.CloudTurn) ElectrocuteTargetCell(strike);
                int impactAge = TickNumber - strike.ImpactTurn;
                if (impactAge == 0)
                {
                    recentStrikes.Add(strike);
                    IgniteBuildingAt(strike.TargetX,strike.TargetZ,strike.Owner,strike);
                    IgniteTimberCell(strike.TargetX,strike.TargetZ);
                    LightningImpact?.Invoke(GridRoutes.Wrap(strike.TargetX, world.Size),
                                            GridRoutes.Wrap(strike.TargetZ, world.Size));
                }
                if (impactAge==0)
                    foreach (var target in angels)
                        if (target.Alive && !Allied(target.Tribe,strike.Owner) &&
                            CellDistance(strike.TargetX,strike.TargetZ,target.X,target.Z)<=2.25f)
                            DamageAngel(target,SummonedAngel.MaxLife/4);
                if (impactAge == 1) StrikeBuildings(strike.TargetX,strike.TargetZ,strike.Owner,bolt:strike);
                if (impactAge >= 1 && impactAge <= 3) ApplyLightningBlast(strike, impactAge);
                if (impactAge >= 3) pendingLightning.RemoveAt(i);
            }
        }

        private void ResetLightning()
        {
            lightningStart = null;
            Book.Reserved[3] = 0;
            pendingLightning.Clear();
            recentStrikes.Clear();
            ClearElectrocutedPeople();
        }
    }
}
