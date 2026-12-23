using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal readonly ShoreRules Shores;
        internal bool OnShores => Shores!=null;
        internal Tribe BannerFor(Tribe owner) => Shores?.BannerFor(owner) ?? owner;
        internal int TribeSlots => tribalHomes.Length;
        internal int WinningSide { get; private set; } = -2;
        internal bool Allied(Tribe a,Tribe b) => a==b || Shores!=null && Shores.Allies(a,b);
        internal bool ActiveTribe(Tribe tribe) => Shores?.Playing(tribe) ?? (uint)tribe<4;
        internal bool Won(Tribe seat) => Shores==null ? SkirmishWon :
            WinningSide>=0 && Shores.SideOf(seat)==WinningSide;

        // The old solo journals depend on the original array sizes. Widen
        // only the per-tribe storage of a skirmish world at creation.
        private IslandSimulation(IPlayfield field,int x,int z,IReadOnlyList<(float x,float z)> units,ShoreRules rules)
            : this(field,x,z,units)
        {
            if(rules==null)return;
            Shores=rules;
            const int n=ShoreRules.Seats;
            int[] Timers(int initial)
            {
                var values=new int[n];
                for(int i=0;i<values.Length;i++)values[i]=initial;
                return values;
            }
            tribalHomes=new (float,float)[n];
            homeAltitudes=new int[n];
            tribalReturn=Timers(-1);
            groundReturnTurns=Timers(-1);
            populationRemovalTurn=new int[n];
            lastTribeDeath=Timers(-1000);
            lastFollowerCast=Timers(-100);
            lastFollowerModel=new int[n];
            lastConvertTurn=Timers(-100);
            rivalCastTurn=Timers(-100);
            rivalFirestormShots=new int[n];
            pupilShares=new int[n];
            shamanAwards=new ManaAward[n];
            lossesToBlue=new int[n];
            levelCounts=new int[n,10];
            escortAngles=new int[n];
            escorts=new List<SimUnit>[n];
            for(int i=0;i<n;i++)
                if(!rules[i].Active)defeatedTribes|=1<<i;
        }

        // The terrain may have been materialised by a renderer or a headless
        // playfield. The identical seat, tree and neutral rosters are used by
        // the host, every guest and replay catch-up.
        internal static IslandSimulation CreateShores(IPlayfield field,EightShores map,ShoreRules rules)
        {
            if(field.Size!=rules.Map.Size || !rules.Map.Equals(map.Design) || rules.Seed!=map.Seed)throw new ArgumentException("Island does not match the lobby.");
            var lead=rules.Map.Camp(rules[0].Start);
            var crew=new List<(float,float)>();
            var others=new List<(Tribe,UnitRole,int,int)>();
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                if(!rules[i].Active)continue;
                int start=rules[i].Start;
                var home=rules.Map.Camp(start);
                if(i!=0)others.Add(((Tribe)i,UnitRole.Shaman,home.x,home.z));
                for(int j=0;j<EightShores.StartingBraves;j++)
                {
                    var p=rules.Map.Brave(start,j);
                    if(i==0)crew.Add(p);
                    else others.Add(((Tribe)i,UnitRole.Brave,p.x,p.z));
                }
            }
            if(rules.Map.BoatTotems)field=new OceanFloor(field,rules.Map);
            var sim=CreateFourTribeMatch(field,lead.x,lead.z,crew,others,rules.Seed,rules);
            sim.IndexTribes();
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                if(!rules[i].Active)continue;
                var home=rules.Map.Camp(rules[i].Start);
                for(int j=0;j<EightShores.StartingBraves;j++)
                {
                    var follower=sim.households[i].Followers[j];
                    var spot=rules.Map.CirclePlace(rules[i].Start,j);
                    follower.X=spot.x;follower.Z=spot.z;
                    sim.Face(follower,home.x,home.z);
                    if(!rules.Training)follower.FoundingTurn=17+j*3;
                }
            }
            sim.StartShrines();
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            sim.ReserveReincarnationSites();
            var trees=new List<(int,int,int)>();
            foreach(var tree in map.Groves)trees.Add((tree.x,tree.z,400));
            sim.StartDwellings(trees);
            var wanderers=new List<(float,float)>();
            foreach(var p in map.Wanderers)wanderers.Add((p.x,p.z));
            sim.StartWildmen(wanderers);
            if(rules.Training)sim.StartPracticeCamps(map);
            sim.StartStewards();
            return sim;
        }

        private void CheckLastSide()
        {
            int side=-1;
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                var tribe=(Tribe)i;
                if(!Shores[i].Active || TribeDefeated(tribe))continue;
                int remaining=Shores.SideOf(tribe);
                if(side>=0 && side!=remaining)return;
                side=remaining;
            }
            WinningSide=side;
            SkirmishEnded=true;
        }
    }
}
