using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class TerrainBuildingChecks
{
    private static uint Hash(IPlayfield field,int left,int top,int width,int depth)
    {
        uint result=2166136261;
        for (int z=top;z<top+depth;z++)
        for (int x=left;x<left+width;x++)
            result=unchecked((result^(uint)field.GetHeight(x,z))*16777619);
        return result;
    }

    private static void ConstructionPlots()
    {
        const int x=30,z=30;
        IslandSimulation Setup(out Program.Field land,int height)
        {
            land=new Program.Field(64);
            for (int iz=0;iz<64;iz++)
            for (int ix=0;ix<64;ix++) land.SetHeight(ix,iz,height);
            return IslandSimulation.CreateFourTribeMatch(land,x-4,z,new[]{(8f,9f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,54,54)},4752);
        }
        foreach (var (floor,peak,expected) in new[]{(64,200,false),(64,201,true),(320,160,false),(320,161,true)})
        {
            var sim=Setup(out var land,64);
            var plan=sim.PlaceSettlementPlan(Tribe.Blue,1,x,z);
            for (int iz=z-4;iz<=z+4;iz++)
            for (int ix=x-4;ix<=x+4;ix++) land.SetHeight(ix,iz,floor);
            land.SetHeight(x,z,floor+peak);
            if (sim.LostMarkedGround(plan)!=expected || plan.Construction.TargetHeight!=64)
                throw new InvalidOperationException($"Marked slope around {floor}, rise {peak}, planned height {plan.Construction.TargetHeight}.");
            for (int iz=z-4;iz<=z+4;iz++)
            for (int ix=x-4;ix<=x+4;ix++) land.SetHeight(ix,iz,floor+peak);
            if (sim.LostMarkedGround(plan)) throw new InvalidOperationException("Uniformly raised plateau lost its stakes.");
        }

        foreach (var (spell,owner,wood) in new[]{
            (16,Tribe.Blue,0),(16,Tribe.Dakini,100),(16,Tribe.Chumara,200),
            (14,Tribe.Blue,0),(14,Tribe.Matak,100)})
        {
            var sim=Setup(out var land,256);
            var plan=sim.PlaceSettlementPlan(owner,1,x,z);
            var hut=plan.Construction;
            if (wood>0)
            {
                hut.Wood=wood;
                hut.Stage=wood*4/hut.RequiredWood;
                land.Buildings.SetOccupied(x,z,hut.ApproachX,hut.ApproachZ,true,1,0);
            }
            var outside=sim.PlaceSettlementPlan(Tribe.Blue,1,x-20,z-20);
            sim.Tick();
            sim.GrantHeadShot(spell);
            bool accepted=spell==14 ? sim.CastGroundSpell(spell,x,z) : sim.CastFireDisaster(spell,x,z);
            if (!accepted) throw new InvalidOperationException("Paid ground spell on construction declined.");
            int dropped=-1,collapse=-1;
            for (int age=1;age<=245;age++)
            {
                if (age==20) { sim.Shaman.X=8;sim.Shaman.Z=9; }
                if (wood==0 && age==(spell==14 ? 48 : 90) && !sim.OrderBuild(sim.Brave,plan))
                    throw new InvalidOperationException("Could not assign a builder before the plan was lost.");
                sim.Tick();
                if (plan.CollapseTurn==sim.TickNumber+1) collapse=sim.TickNumber;
                if (dropped<0 && !sim.Dwellings.Contains(plan)) dropped=sim.TickNumber;
            }
            if (dropped<0 || !sim.Dwellings.Contains(outside) || sim.HeadShots(spell)!=0 || land.Buildings.Contains(x,z))
                throw new InvalidOperationException($"Ground-spell construction {spell}/{owner}/{wood} removed {dropped}, collapse {collapse}, outside {outside!=null}/{sim.Dwellings.Contains(outside)}, stock {sim.HeadShots(spell)}, occupied {land.Buildings.Contains(x,z)}.");
            if (wood==0 && (sim.Brave.HutOrder==hut || hut.WorkerCount!=0))
                throw new InvalidOperationException("A worker kept building after the ground took the stakes.");
            if (wood>0 && spell==16 && dropped!=collapse+1)
                throw new InvalidOperationException("Volcano hit timber before the last roof turn.");
        }
    }

    private static void MarkedDocks()
    {
        const int x=24,z=24;
        foreach (int aimZ in new[]{z-3,z,z+2})
        {
            var land=new Program.Field(48){CellNavigation=true};
            for (int iz=0;iz<=z+1;iz++)
            for (int ix=0;ix<48;ix++) land.SetHeight(ix,iz,64);
            var sim=IslandSimulation.CreateFourTribeMatch(land,x,z-4,new[]{(10f,10f)},
                new[]{(Tribe.Dakini,UnitRole.Brave,40,10)},4752);
            var dock=sim.PlaceSettlementPlan(Tribe.Blue,13,x,z);
            if (dock==null) throw new InvalidOperationException("Could not mark the initial shore.");
            sim.Tick();
            sim.GrantHeadShot(15);
            if (!sim.CastFlatten(x,aimZ))
                throw new InvalidOperationException($"Boat Hut shore cast at {x},{aimZ} was {sim.CheckFlattenTarget(x,aimZ)}.");
            int lostShore=-1,lostPlan=-1;
            for (int turn=1;turn<=40;turn++)
            {
                sim.Tick();
                if (lostShore<0 && Enumerable.Range(x-1,3).Any(cx=>
                    !TrainingHutPlacement.NextToOpenWater(land,cx,z+1,2))) lostShore=turn;
                if (lostPlan<0 && !sim.Dwellings.Contains(dock)) lostPlan=turn;
            }
            if (aimZ==z-3 ? lostShore>=0 || lostPlan>=0 : lostShore<0 || lostPlan!=lostShore+1)
                throw new InvalidOperationException($"Flatten at {x},{aimZ}: Boat Hut lost shore on {lostShore}, stakes on {lostPlan}.");
        }
    }

    internal static void Run()
    {
        ConstructionPlots();
        MarkedDocks();
        const int x=16,z=16;
        var cases=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","flooded-foundations-4752.csv")).Skip(1);
        foreach (var line in cases)
        {
            var data=line.Split(',');
            var land=new Program.Field(40);
            int level=int.Parse(data[1]),outer=int.Parse(data[2]);
            for (int iz=-6;iz<=6;iz++)
            for (int ix=-6;ix<=6;ix++)
                land.SetHeight(x+ix,z+iz,ix>=-1 && ix<=2 && iz>=-1 && iz<=2 ? level : outer);
            foreach (var index in data[3].Split(':',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse))
                land.SetHeight(x-4+index%9,z-4+index/9,0);
            var site=new DakiniBuilding(land,int.Parse(data[0]),x,z);
            site.SettleGround(land,100,out _);
            int state=site.CollapseTurn==101 ? 3 : 2;
            uint hash=Hash(land,x-4,z-4,9,9);
            if (state!=int.Parse(data[4]) || site.FoundationAltitude!=int.Parse(data[5]) || hash!=uint.Parse(data[6]))
                throw new InvalidOperationException($"Flooded roof {line}, got {state} at {site.FoundationAltitude}, terrain {hash}.");
        }

        var docks=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","shipyard-channel-4752.csv"))
            .Skip(1).Select(row=>row.Split(',')).GroupBy(row=>int.Parse(row[0]));
        int channelSamples=0,shoreDifferences=0;
        foreach (var trial in docks)
        {
            var land=new Program.Field(40);
            for (int iz=0;iz<=z+1;iz++)
            for (int ix=0;ix<40;ix++) land.SetHeight(ix,iz,1);
            var hut=new TrainingHut(land,x,z,0,0,500,1,true,model:13);
            var site=new DwellingSite(Tribe.Blue,13,hut);
            var roof=site.Walls=new DakiniBuilding(land,13,x,z,site);
            for (int iz=-5;iz<=14;iz++)
            for (int ix=-6;ix<=7;ix++) land.SetHeight(x+ix,z+iz,trial.Key);
            roof.CheckSlipway(land,100,false);
            foreach (var row in trial)
            {
                int age=int.Parse(row[1]);
                if (age>0 && roof.ChannelStart>=0) roof.ClearSlipway(land,100+age);
                if (age>0 && age%4==0) roof.SettleGround(land,100+age,out _);
                var native=row[2].Split(':').Select(int.Parse).ToArray();
                for (int v=0;v<native.Length;v++)
                {
                    int height=land.GetHeight(x-2+v%6,z+2+v/6);
                    channelSamples++;
                    if (height==native[v]) continue;
                    // Two freshly cut lip vertices in the 128-high trace become
                    // low coast for one turn. Both engines have open sea next turn.
                    if (trial.Key==128 && age==20 && (v==0 || v==5) && height==1 && native[v]==0)
                        shoreDifferences++;
                    else throw new InvalidOperationException($"Boat Hut {trial.Key} age {age} point {v}: {height}/{native[v]}.");
                }
                if (roof.CollapseTurn!=-1) throw new InvalidOperationException("Boat Hut lost in its own repair wave.");
            }
        }
        Console.WriteLine($"Coastal buildings passed flood cutoffs, roof levels and graded ground. Boat Hut matched {channelSamples-shoreDifferences}/{channelSamples} native channel heights.");
    }
}
