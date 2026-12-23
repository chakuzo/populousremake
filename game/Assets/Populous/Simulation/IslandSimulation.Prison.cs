using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal bool Imprisoned, PrisonWalking;
    }

    public sealed partial class IslandSimulation
    {
        internal DakiniBuilding Prison { get; private set; }
        private int prisonWalkTurn;
        private float prisonWalkX,prisonWalkZ;

        // The practice stages the rescue party at the authored prison, after the
        // crossing. The map's original village and the campaign timer are separate.
        internal static IslandSimulation CreatePrisonRescue(IPlayfield world,int x,int z,Tribe owner,int seed)
        {
            var rescuers=new List<(float x,float z)>();
            for(int i=0;i<6;i++) rescuers.Add((GridRoutes.Wrap(x+i%3-1,world.Size),GridRoutes.Wrap(z+3+i/3,world.Size)));
            var sim=new IslandSimulation(world,x,z,rescuers) { IsSkirmish=true,
                combatRandom=new Random(seed),buildingRandom=new Random(seed),swarmRandom=new Random(unchecked(seed+2)) };
            sim.Shaman.SetLife(sim.RollShamanLife());
            sim.Shaman.Imprisoned=true;
            sim.prisonWalkTurn=sim.buildingRandom.Next(20,50);
            sim.Prison=new DakiniBuilding(world,19,x,z,owner:owner);
            sim.RegisterRoof(sim.Prison);
            sim.dakiniBuildings.Add(sim.Prison);
            sim.SwarmCharges=sim.BlastCharges=sim.LightningCharges=sim.LandBridgeCharges=StoneHead.MaximumCharges;
            return sim;
        }

        private void AdvancePrison()
        {
            if (!Shaman.Imprisoned) return;
            if (Prison.Destroyed)
            {
                Shaman.PrisonWalking=false;
                if (TickNumber<Prison.LastLossTurn+3) return;
                Shaman.Imprisoned=false;
                return;
            }
            if (!Shaman.PrisonWalking)
            {
                if (TickNumber<prisonWalkTurn) return;
                // The captive alternates pausing and walking across the cage
                // toward one of the four cardinal bars, ~360 native units out.
                int side=buildingRandom.Next(4);
                prisonWalkX=GridRoutes.Wrap(Prison.X+(side==0 ? .7f : side==2 ? -.7f : 0),world.Size);
                prisonWalkZ=GridRoutes.Wrap(Prison.Z+(side==1 ? .7f : side==3 ? -.7f : 0),world.Size);
                Face(Shaman,prisonWalkX,prisonWalkZ);
                Shaman.PrisonWalking=true;
            }
            float dx=GridRoutes.Delta(Shaman.X,prisonWalkX,world.Size),dz=GridRoutes.Delta(Shaman.Z,prisonWalkZ,world.Size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            const float stride=108f/512;
            if (distance<=stride)
            {
                Shaman.X=prisonWalkX;Shaman.Z=prisonWalkZ;
                Shaman.PrisonWalking=false;
                prisonWalkTurn=TickNumber+buildingRandom.Next(20,60);
                return;
            }
            Shaman.X=GridRoutes.Wrap(Shaman.X+dx*stride/distance,world.Size);
            Shaman.Z=GridRoutes.Wrap(Shaman.Z+dz*stride/distance,world.Size);
        }
    }
}
