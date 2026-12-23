using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PopulousRemake;

internal static class InfernoNavalCrewChecks
{
    private enum DockLoss { None, BeforeDecision, DuringCrossing }

    internal static void Run(string level)
    {
        foreach (var owner in new[]{Tribe.Chumara,Tribe.Matak})
        {
            Crossing(level,owner,3,false,DockLoss.None);
            Crossing(level,owner,3,true,DockLoss.None);
            Crossing(level,owner,1,false,DockLoss.None);
            Crossing(level,owner,3,false,DockLoss.BeforeDecision);
            Crossing(level,owner,3,false,DockLoss.DuringCrossing);
        }
        Crossing(level,Tribe.Matak,3,false,DockLoss.None,airshipX:38);
        Crossing(level,Tribe.Matak,3,false,DockLoss.None,airshipX:48);
        Crossing(level,Tribe.Matak,3,false,DockLoss.None,airshipX:48,shoreContact:true);
        foreach (var roofs in new[]{
            Array.Empty<(int,int,int)>(),
            new[]{(1,27,34)},
            new[]{(1,40,33)},
            new[]{(1,27,31),(1,36,38)},
            new[]{(1,27,31),(13,36,38)}
        }) Crossing(level,Tribe.Matak,3,false,DockLoss.None,blueRoofs:roofs);
        LightningBeyondContact(level);
        foreach (int funds in new[]{181000,209000,211000,389000,391000})
            Crossing(level,Tribe.Matak,3,false,DockLoss.None,airshipX:48,shoreContact:true,crossingFunds:funds);
    }

    private static void LightningBeyondContact(string level)
    {
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        var sim=InfernoChecks.LoadMatch(level,out _,plans);
        var shaman=sim.Enemies.Single(p=>p.Tribe==Tribe.Matak && p.Role==UnitRole.Shaman);
        var boat=sim.LaunchVehicle(Tribe.Matak,1,51,127);
        typeof(IslandSimulation).GetMethod("Board",BindingFlags.NonPublic|BindingFlags.Instance)
            .Invoke(sim,new object[]{shaman,boat});
        var hut=InfernoChecks.PlantTarget(sim,Tribe.Dakini,1,39,122);
        hut.Construction.Wood=hut.Construction.RequiredWood;
        hut.Construction.Stage=4;
        // The second bank defender is across the map seam and beyond Lightning range.
        sim.AddSettlementBrave(Tribe.Dakini,43,126);
        sim.AddSettlementBrave(Tribe.Dakini,40,1);
        plans.Single(p=>p.Owner==Tribe.Matak).Mana=900000;
        var hits=new List<(float x,float z)>();
        sim.RivalSpellCast+=(owner,model,x,z)=>{if (owner==Tribe.Matak && model==3) hits.Add((x,z));};
        while(sim.TickNumber<32 && hits.Count==0) sim.Tick();
        if (!hits.Contains((39,122)) || shaman.Boat!=boat)
            throw new InvalidOperationException("Matak missed the Dakini hut beyond the reported landing contact.");
    }

    private static void Crossing(string level,Tribe owner,int count,bool staffed,DockLoss loss,int airshipX=-1,bool shoreContact=false,int crossingFunds=-1,
        (int model,int x,int z)[] blueRoofs=null)
    {
        bool yellow=owner==Tribe.Chumara;
        int decision=yellow ? 4031 : 3453;
        var world=new Program.Field(128){CellNavigation=true};
        using (var map=new BinaryReader(File.OpenRead(level)))
            for(int z=0;z<128;z++) for(int x=0;x<128;x++) world.SetHeight(x,z,map.ReadUInt16());
        TerrainSurface.PrepareCoast(world);
        int xDock=yellow ? 82 : 58,zDock=yellow ? 29 : 105;
        int xLand=yellow ? 84 : 59,zLand=yellow ? 29 : 101;
        var roster=new List<(Tribe,UnitRole,int,int)>();
        void Add(UnitRole role,int number)
        {
            for (int n=0;n<number;n++) roster.Add((owner,role,xLand+n%2,zLand-n%3));
        }
        Add(UnitRole.Brave,3);
        if (yellow) Add(UnitRole.Spy,3);
        else { Add(UnitRole.Warrior,8); Add(UnitRole.Firewarrior,8); Add(UnitRole.Shaman,1); }
        var sim=IslandSimulation.CreateFourTribeMatch(world,31,30,new[]{(31f,31f),(32f,32f)},roster,4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        while(sim.TickNumber<decision-32) sim.Tick();
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        DwellingSite Site(Tribe tribe,int model,int x,int z,int orientation)
        {
            var site=(DwellingSite)typeof(IslandSimulation).GetMethod("CreateSettlementSite",flags)
                .Invoke(sim,new object[]{tribe,model,x,z,orientation});
            site.Construction.Wood=site.Construction.RequiredWood;
            site.Construction.Stage=4;
            return site;
        }
        var yard=Site(owner,13,xDock,zDock,yellow ? 3 : 0);
        if (blueRoofs==null)
            Site(Tribe.Blue,yellow ? 8 : 13,airshipX>=0 ? 36 : 31,airshipX>=0 ? 38 : 35,0);
        else foreach (var roof in blueRoofs) Site(Tribe.Blue,roof.model,roof.x,roof.z,0);
        if (shoreContact)
        {
            // Occupied banks on the recorded paid raid. The first target belongs
            // to Dakini, followed by Blue Braves in and around their homes.
            Site(Tribe.Dakini,1,39,122,0);
            Site(Tribe.Dakini,1,40,5,0);
            Site(Tribe.Blue,3,36,25,0);
            Site(Tribe.Blue,1,37,29,0);
            Site(Tribe.Blue,6,35,34,0);
            foreach (var (x,z) in new[]{(40,3),(41,3),(40,3),(39,127),(42,2)})
                sim.AddSettlementBrave(Tribe.Dakini,x,z);
            foreach (var (x,z) in new[]{(33,27),(36,26),(37,28),(37,28),(32,27),(36,26),(37,28),(37,28),(34,24)})
                sim.AddSettlementBrave(Tribe.Blue,x,z);
        }
        sim.Tick();
        if (loss==DockLoss.BeforeDecision) yard.Walls.Hit(30000);
        while(sim.TickNumber<decision-1) sim.Tick();
        var workers=sim.Enemies.Where(p=>p.Role==UnitRole.Brave).ToArray();
        for(int i=0;i<count;i++)
        {
            var hull=sim.LaunchVehicle(owner,1,2*xDock-yard.Construction.ApproachX,2*zDock-yard.Construction.ApproachZ);
            if (staffed) typeof(IslandSimulation).GetMethod("Board",flags).Invoke(sim,new object[]{workers[i],hull});
        }
        var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
        sim.StartInfernoOpponents(plans);
        plans.Single(p=>p.Owner==owner).Mana=900000;
        if (!yellow) InfernoStrategyChecks.Stage(sim,"GreenStrategyStage",1);
        if (blueRoofs!=null && blueRoofs.Length==0)
        {
            sim.Shaman.X=40;sim.Shaman.Z=33;
            foreach (var brave in sim.Braves) { brave.X=40; brave.Z=33; }
        }
        int first=-1,landing=-1,maxCrew=0;
        var riders=new HashSet<SimUnit>();
        var pilots=new HashSet<SimUnit>();
        var balloon=airshipX>=0 ? sim.LaunchVehicle(Tribe.Blue,3,airshipX,32) : null;
        var shaman=sim.Enemies.FirstOrDefault(p=>p.Role==UnitRole.Shaman);
        int captured=-1,spell=-1,returnOrder=-1,arrival=-1;
        (int x,int z)? erosionTarget=null;
        var casts=new List<(int turn,int model,bool aboard)>();
        sim.RivalSpellCast+=(tribe,model,x,z)=>
        {
            if (tribe==owner && model==10) erosionTarget=((int)x,(int)z);
            if (shoreContact && tribe==owner) casts.Add((sim.TickNumber,model,shaman.Boat!=null));
        };
        sim.GroundSpellStarted+=cast=>
        {
            if (cast.Model==10 && cast.Fire.Owner==Tribe.Matak && spell<0) spell=sim.TickNumber;
        };
        int landedEscorts=-1,homeByBoat=-1;
        bool shamanLandedAtBlue=false;
        SimBoat outbound=null;
        bool withdrawn=crossingFunds>=0 && crossingFunds<210000;
        bool expect=count>=2 && loss!=DockLoss.BeforeDecision;
        for(int i=0;i<(expect ? 1600 : 100);i++)
        {
            if (crossingFunds>=0 && first>=0 && sim.TickNumber>=first+64 && landedEscorts<0)
                plans.Single(p=>p.Owner==owner).Mana=crossingFunds;
            sim.Tick();
            if (shaman?.Boat!=null && outbound==null) outbound=shaman.Boat;
            // A later Blue movement order does not redirect a fleet assembling for the earlier area.
            if (blueRoofs!=null && blueRoofs.Length==0 && sim.TickNumber==decision+1)
            {
                sim.Orders.OrderMove(sim.Shaman,27,34);
                foreach (var brave in sim.Braves) sim.Orders.OrderMove(brave,27,34);
            }
            if (outbound!=null && shaman.Boat!=outbound && shaman.X<50 && shaman.Z<50) shamanLandedAtBlue=true;
            if (outbound!=null && riders.Count==4 && riders.Where(p=>p.Role!=UnitRole.Shaman)
                .All(p=>p.Boat==null && p.X<50 && p.Z<50) && landedEscorts<0) landedEscorts=sim.TickNumber;
            if (withdrawn && landedEscorts>=0 && shaman.Boat==null && Math.Abs(shaman.X-78)<2 && Math.Abs(shaman.Z-84)<2)
                {homeByBoat=sim.TickNumber;break;}
            if (staffed) foreach(var worker in workers) if (worker.Boat==null && worker.IsAirborne) pilots.Add(worker);
            if (i==0 && (yellow ? sim.YellowStrategyStage : sim.GreenStrategyStage)!=(yellow ? 0 : 1)+(expect ? 1 : 0))
                throw new Exception($"{owner} advanced the wrong naval stage (hulls {count}, loss {loss}).");
            foreach(var boat in sim.Boats.Where(b=>b.Model==1 && b.Tribe==owner && b.Passengers.Any(p=>p.Role!=UnitRole.Brave)))
            {
                if (first<0) first=sim.TickNumber;
                if (boat.Passengers.Any(p=>p.Role==UnitRole.Brave)) throw new Exception("Unexpected shipwright in the landing party.");
                foreach(var p in boat.Passengers) riders.Add(p);
                maxCrew=Math.Max(maxCrew,boat.Passengers.Count);
            }
            if (loss==DockLoss.DuringCrossing && first==sim.TickNumber) yard.Walls.Hit(30000);
            if (landing<0 && riders.Count==(yellow ? 1 : 4) && riders.All(p=>p.Boat==null && p.IsAlive && p.X<50 && p.Z<50) &&
                (!yellow || riders.Single().SabotageTarget!=null)) landing=sim.TickNumber;
            if (balloon!=null && spell>=0)
            {
                if (returnOrder<0 && (shaman.BalloonDestination==(78,84) || shaman.KeepsDestination(78,84))) returnOrder=sim.TickNumber;
                if (captured<0 && shaman.Boat==balloon) captured=sim.TickNumber;
                if (returnOrder>=0 && Math.Abs(shaman.X-78)<2 && Math.Abs(shaman.Z-84)<2) arrival=sim.TickNumber;
            }
            if (landing>=0 && (blueRoofs==null || erosionTarget.HasValue) && (balloon==null || arrival>=0 || returnOrder>=0 && !shaman.IsAlive)) break;
        }
        Console.WriteLine($"{owner} hulls {count}, staffed {staffed}, yard loss {loss}: boarded {first}, landed {landing}, largest crew {maxCrew}, pilots released {pilots.Count}.");
        if (crossingFunds>=0)
        {
            bool fired=casts.Any(c=>c.model==3 && c.aboard && c.turn<=landedEscorts);
            bool wantedLightning=crossingFunds<210000 || crossingFunds>=390000;
            Console.WriteLine($"Matak {crossingFunds} mana afloat: crew landed {landedEscorts}, Erosion {spell}, home by boat {homeByBoat}, deck Lightning {fired}.");
            if (landedEscorts<first || withdrawn!=(homeByBoat>landedEscorts) || withdrawn==shamanLandedAtBlue || withdrawn==(spell>0) || fired!=wantedLightning)
                throw new Exception("Raid ignored the purse needed for its Erosion.");
            return;
        }
        if (blueRoofs!=null)
        {
            var candidates=blueRoofs.Where(r=>r.model==13).Select(r=>(r.x,r.z)).ToArray();
            if (candidates.Length==0) candidates=blueRoofs.Select(r=>(r.x,r.z)).ToArray();
            if (candidates.Length==0) candidates=new[]{(40,33)};
            if (!erosionTarget.HasValue || !candidates.Contains(erosionTarget.Value))
                throw new InvalidOperationException($"Matak naval Erosion missed its village target at {erosionTarget}.");
        }
        if (!expect && first!=-1) throw new InvalidOperationException("A blocked raid still sent passengers.");
        if (expect && (first<decision || landing<=first || maxCrew!=(yellow ? 1 : 4)))
            throw new InvalidOperationException("The naval party missed the crossing or brought an unexpected rider.");
        if (staffed && (pilots.Count!=count || workers.Any(p=>!p.IsAlive || p.IsDrowning)))
            throw new InvalidOperationException("A shipwright failed to get back to land.");
        if (balloon!=null)
        {
            Console.WriteLine($"Matak landed at {landing}, cast Erosion {spell}, ordered home {returnOrder}, boarded airship {captured}, reached tower {arrival}.");
            if (spell<=landing || returnOrder!=spell+1 || airshipX==38 && arrival<=returnOrder || (captured>=0)!=(airshipX==38))
                throw new InvalidOperationException("The landed Shaman missed her independent homeward trip.");
        }
        if (shoreContact)
        {
            Console.WriteLine($"Matak along occupied banks: {string.Join(", ",casts)}.");
            if (!casts.Any(c=>c.aboard && c.model==3 && c.turn<landing) ||
                casts.Count(c=>c.model==3 && c.turn<spell)!=3 || !casts.Any(c=>!c.aboard && c.model==10 && c.turn==spell) ||
                !casts.Any(c=>c.model==3 && !c.aboard && c.turn>spell))
                throw new InvalidOperationException("Matak missed the moving deck cast or the scheduled shore spell.");
        }
    }
}
