using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private readonly List<(int turn,SimUnit caster,Action release)> deckLaunches=new();

        private void FollowDeck(SimUnit caster,LandBridgeFlight flight,float targetX,float targetZ)
        {
            if (caster.Boat!=null || caster.InGuardTower)
                ScheduleDeckRelease(caster,()=>flight.AimFrom(world,caster,targetX,targetZ));
        }

        private void ScheduleDeckRelease(SimUnit caster,Action release)
        {
            deckLaunches.Add((TickNumber+(OnShores?LandBridgeFlight.ShoreLaunch:LandBridgeFlight.ShotStartTurn)-1,caster,release));
        }

        private void AdvanceDeckReleases()
        {
            for(int i=deckLaunches.Count-1;i>=0;i--)
            {
                var launch=deckLaunches[i];
                if(launch.turn>TickNumber) continue;
                if(launch.caster.IsAlive) launch.release();
                deckLaunches.RemoveAt(i);
            }
        }
    }
}
