using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal const int OpeningCircleTurn=14, ReturnLead=5;
        private readonly int[] groundReturnTurns={-1,-1,-1,-1};

        private static int CircleAltitude(int height) => Math.Max(64,((height+31)/64)*64);

        private void BeginReincarnation(Tribe tribe)
        {
            int i=(int)tribe;
            var home=tribalHomes[i];
            groundReturnTurns[i]=TickNumber+ReturnLead;
            ReincarnationStarted?.Invoke(tribe,home.x,home.z);
        }

        internal IEnumerable<(int start,float x,float z,Tribe owner)> ReincarnationsSince(int firstTurn)
        {
            for (int i=0;i<groundReturnTurns.Length;i++)
            {
                if(!ActiveTribe((Tribe)i))continue;
                if (computerOpenings!=null && TickNumber>=OpeningCircleTurn && firstTurn<=OpeningCircleTurn)
                    yield return (OpeningCircleTurn,tribalHomes[i].x,tribalHomes[i].z,(Tribe)i);
                int start=groundReturnTurns[i]-ReturnLead;
                if (groundReturnTurns[i]>=0 && start>=firstTurn)
                    yield return (start,tribalHomes[i].x,tribalHomes[i].z,(Tribe)i);
            }
        }

        private bool AdvanceReincarnationGround()
        {
            if (ArmageddonActive) return false;
            if (TickNumber==OpeningCircleTurn && computerOpenings!=null)
                for (int i=0;i<tribalHomes.Length;i++)
                    if(ActiveTribe((Tribe)i))ReincarnationStarted?.Invoke((Tribe)i,tribalHomes[i].x,tribalHomes[i].z);

            bool changed=false;
            for (int i=0;i<groundReturnTurns.Length;i++)
            {
                int age=TickNumber-groundReturnTurns[i];
                if(groundReturnTurns[i]>=0 && age>=-2 && age<=16 && !TribeDefeated((Tribe)i))
                    changed|=RestoreCircle(i);
            }
            return changed;
        }
    }
}
