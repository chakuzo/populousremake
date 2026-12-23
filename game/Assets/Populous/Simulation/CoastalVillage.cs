using System;
using System.IO;
using System.Threading;

namespace PopulousRemake
{
    // A playable mid-match opening. Run ordinary orders in the same simulation
    // as the player's build, so a later F9/F8 replays the opening as well.
    // No save slot, map edits, spawned troops or frozen opponents are needed.
    internal static class CoastalVillage
    {
        internal const int Seed=4752, Takeover=6230;

        // Identify the authored opening in existing saves without adding
        // a flag to the file format. A seed alone also fits a fresh match.
        internal static bool IsOpening(InfernoJournal record)
        {
            if(record==null || record.Seed!=Seed || !record.FullSpellbook || record.SavedTurn<Takeover)return false;
            using var orders=record.Entries.GetEnumerator();
            bool House(int x,int z,int facing)
            {
                if(!orders.MoveNext())return false;
                var plan=orders.Current;
                var a=plan.Arguments;
                return plan.Turn==64 && plan.Kind==InfernoOrder.Place && a.Length==5 &&
                    a[0]==(int)Tribe.Blue && a[1]==1 && a[2]==x && a[3]==z && a[4]==facing;
            }
            return House(26,37,0) && House(23,33,3) && House(22,37,3);
        }

        internal static InfernoJournal Prepare(IslandSimulation sim,CancellationToken stop,Action<int> progress)
        {
            var orders=sim.Orders;
            var record=orders.Journal;
            if(record==null || record.Seed!=Seed || !record.FullSpellbook || sim.TickNumber!=0)
                throw new InvalidOperationException("The coastal village needs a fresh seeded solo match.");

            void At(int turn)
            {
                while(sim.TickNumber<turn)
                {
                    if((sim.TickNumber&63)==0)
                    {
                        stop.ThrowIfCancellationRequested();
                        progress?.Invoke(sim.TickNumber);
                    }
                    if(sim.SkirmishEnded)throw new InvalidDataException("The island changed before the village could be settled.");
                    sim.Tick();
                }
            }

            DwellingSite Plan(int model,int x,int z,int facing=0)=>
                orders.PlaceSettlementPlan(Tribe.Blue,model,x,z,facing) ??
                throw new InvalidDataException($"The village plan at {x}, {z} no longer fits this island.");

            SimUnit Person(int index)
            {
                for(int i=0;i<sim.ActiveBraveCount;i++)
                {
                    var p=sim.Braves[i];
                    if(p.IsAlive && p.Tribe==Tribe.Blue && index--==0)return p;
                }
                return null;
            }

            void Build(DwellingSite site,params int[] crew)
            {
                foreach(int i in crew)
                    if(Person(i) is SimUnit p)orders.OrderBuild(p,site);
            }
            void Enter(DwellingSite house,params int[] people)
            {
                foreach(int i in people)
                    if(Person(i) is SimUnit p)orders.OrderEnterDwelling(p,house);
            }
            void Train(DwellingSite school,params int[] people)
            {
                foreach(int i in people)
                    if(Person(i) is SimUnit p)orders.OrderTrain(p,school);
            }
            void Walk(int i,int x,int z)
            {
                if(Person(i) is SimUnit p)orders.OrderMove(p,x,z);
            }
            void Convert(int turn,int x,int z)
            {
                At(turn);
                orders.CastSpell(17,x,z);
            }

            At(64);
            var east=Plan(1,26,37);
            var south=Plan(1,23,33,3);
            var west=Plan(1,22,37,3);
            Build(east,0,1);Build(south,2,3);Build(west,4,5);
            Convert(64,24,34);Convert(94,36,28);Convert(124,21,32);Convert(154,29,39);

            // Housing expands the buildable coastline. Leave the road to
            // the northern balloon yard clear between the two schools.
            At(960);
            var lodge=Plan(7,30,38);
            var kiln=Plan(8,34,38);
            var temple=Plan(5,38,33,1);
            var tower=Plan(4,27,34);
            var spies=Plan(6,24,28,3);
            var yard=Plan(15,26,43,2);
            var dock=Plan(13,29,24,2);
            Plan(17,34,25);
            Build(lodge,0,1,4);Build(kiln,2,3,5);Build(temple,6,7,8);Build(tower,9,10,11);
            Convert(1770,37,31);Convert(1806,33,28);Convert(1842,32,39);Convert(1878,38,28);
            At(2840);
            Build(spies,0,1,2,3);Build(yard,5,6,7);Build(dock,8,9,10,11);
            // Fill the kiln, then settle the western house early enough for
            // the residents to gather timber and put on a second storey.
            Train(kiln,4,12);
            Enter(west,13);

            At(3800);
            Train(lodge,1,2);Train(temple,6);Train(spies,8);
            Convert(3800,35,30);Convert(3836,36,25);Convert(3872,38,27);
            At(4140);
            Enter(west,11,16);
            Convert(5400,38,38);
            At(5600);
            orders.OrderMove(sim.Shaman,28,36);
            At(5910);
            orders.OrderMove(sim.Shaman,28,34);
            Walk(1,29,34);Walk(2,30,34);Walk(4,29,35);Walk(6,31,34);Walk(8,28,33);
            Enter(east,0,3,5);Enter(south,7,9,10);
            Walk(12,27,35);Walk(14,26,34);Walk(15,27,34);
            At(Takeover);

            // This is a camera and selection bookmark, not a new set of rules.
            record.SavedTurn=sim.TickNumber;
            record.SavedState=sim.InfernoStateFingerprint();
            record.Selection=new[]{0};
            record.CameraX=28.3f;record.CameraZ=36.9f;
            record.Heading=17;record.Distance=16.2f;
            // Supply the usual four editable map points for the village only.
            // They are part of its opening save and may be rebound freely.
            record.MapPoints=new (float x,float z,float heading)?[]
            {
                (record.CameraX,record.CameraZ,record.Heading), // Z, tower square
                (29f,24f,29f),                                // X, slips
                (26f,43f,170f),                               // C, balloon yard
                (37f,32.6f,65f)                               // V, temple
            };
            return record;
        }
    }
}
