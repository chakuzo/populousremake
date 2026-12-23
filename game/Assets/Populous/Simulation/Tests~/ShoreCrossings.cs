using System;
using System.Linq;
using PopulousRemake;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal int ReviewVillage()
        {
            using var view=As(Tribe.Blue);
            return stewards[0].ReviewVillage();
        }
        private sealed partial class ShoreSteward
        {
            internal int ReviewVillage()
            {
                Census();
                nextRefuge=0;
                FindRefuge();
                return campSlot;
            }
        }
    }
}

internal static partial class ShoreChecks
{
    private static void ReachHighGround()
    {
        var map=new ShoreMap(ShoreLayout.Highlands,ShoreScale.Grand,8,totems:false);
        var (sim,field)=World(new ShoreRules(Roster(2,2),7203,map:map));
        for(int t=0;t<490;t++)sim.Tick();
        var (x,z)=map.Mesa;
        int foothill=z+map.MesaRadius+4;
        var stranded=sim.MyPeople.First();
        sim.OrderStop(stranded);
        stranded.X=x-2;stranded.Z=z;
        Check(GridRoutes.Find(field,x,foothill,x,z)==null,"highland ascent already open");
        sim.SetViewer(Tribe.Dakini);
        sim.Leader.X=x;sim.Leader.Z=foothill+6;
        sim.GrantHeadShot(12);
        int bridge=0;
        sim.BridgeStarted+=()=>bridge++;
        Check(sim.SetSteward(Tribe.Dakini,ShorePlayer.Medium),"enable mountain expedition");
        for(int n=0;n<520 && bridge==0;n++)sim.Tick();
        for(int n=0;n<100;n++)sim.Tick();
        Check(bridge>0 && GridRoutes.Find(field,x,foothill,x,z)!=null,"AI never bridged the mesa");
        Console.WriteLine("A computer Shaman opened the Highlands shelf to reach a stranded enemy.");
    }

    private static void Crossings(string[] args)
    {
        IslandSchool();
        ReachHighGround();
        if(args.Contains("rebuild"))
        {
            LostBuilders();
            Refuge();
            DisplacedShipwright();
            LandlockedPort();
            RebuildHarbour(false);
            RebuildHarbour(true);
        }
        bool sweep=args.Contains("sweep");
        int failures=0;
        int seed=args.Contains("seed") ? int.Parse(args[Array.IndexOf(args,"seed")+1]) : ShoreRules.StandardSeed;
        foreach(var scale in Enum.GetValues<ShoreScale>())
        foreach(var layout in new[]{ShoreLayout.Straits,ShoreLayout.Ocean,ShoreLayout.Rift,ShoreLayout.Archipelago})
        foreach(var skill in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
        {
            if(!sweep && (scale!=ShoreScale.Standard || skill!=ShorePlayer.Medium))continue;
            int camps=args.Contains("camps")?int.Parse(args[Array.IndexOf(args,"camps")+1]):8;
            var map=new ShoreMap(layout,scale,camps);
            var lobby=new ShoreLobby("Host",false);
            lobby.SetMap(map,false);
            var roster=Roster(2,1,skill);
            for(int i=0;i<8;i++)roster[i]=roster[i].With(start:lobby.Seats[i].Start);
            var (sim,field)=World(new ShoreRules(roster,seed,map:map));
            var red=Tribe.Dakini;
            var leader=sim.LeaderOf(red);
            var start=map.Camp(roster[1].Start);
            sim.SetViewer(red);
            var dest=map.Camp(0);
            int crew=0,arrival=0,firstLoss=0;
            bool path=false;
            int limit=14000;
            for(int i=1;i<=limit && !sim.SkirmishEnded;i++)
            {
                sim.Tick();
                if(i%12!=0)continue;
                foreach(var ship in sim.Boats)
                    if(ship.Tribe==red && ship.Landing.Count>0)crew=Math.Max(crew,ship.Passengers.Count);
                if(!path && layout==ShoreLayout.Straits && i%240==0)
                    path=GridRoutes.Find(field,start.x,start.z,dest.x,dest.z)!=null;
                if(arrival==0 && sim.MyPeople.Any(u=>u.Tribe==red && u.IsAlive && u.Boat==null &&
                   Math.Abs(u.X-dest.x)<10 && Math.Abs(u.Z-dest.z)<10))arrival=i;
                if(firstLoss==0 && sim.TribePopulation(Tribe.Blue)<9)firstLoss=i;
                if(args.Contains("trace") && i%600==0)
                    Console.WriteLine($"{i} {layout} {skill} pop {sim.TribePopulation(red)} leader {leader.X:F1},{leader.Z:F1}, walk {leader.HasDestination}:{leader.GoalX},{leader.GoalZ} hit {leader.HasAttackOrder}, shots {sim.StrategyOf(red)} bridge {sim.SpellShots(12)}/{sim.SpellRecharge(12):F2} "+
                      "huts "+string.Join(",",sim.Dwellings.Where(d=>d.Tribe==red).Select(d=>d.Model+(d.Complete?"/"+d.Occupants.Count:"*"+d.Construction.WorkerCount)))+
                      " ships "+string.Join(" ",sim.Boats.Select(b=>$"{b.X:0},{b.Z:0}/{b.Passengers.Count}/{b.Landing.Count}/{b.Route?.Count}")));
                if(!args.Contains("verdict") && arrival>0 && firstLoss>0 && (path || crew>=2))break;
            }
            bool pass=(layout==ShoreLayout.Straits ? path : crew>=2) && arrival>0 && firstLoss>0;
            if(!pass)failures++;
            Console.WriteLine($"{(pass?"OK":"FAIL")} {map.Name} {scale} {skill} bridge {path}, crew {crew}, arrival {arrival}, loss {firstLoss}, turn {sim.TickNumber} winner {sim.WinningSide}");
        }
        Check(failures==0,$"{failures} failed crossings");
    }

    private static (IslandSimulation sim,Program.Field field) BusyPort()
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,6);
        var lobby=new ShoreLobby("Host",false);
        lobby.SetMap(map,false);
        var roster=Roster(2);
        for(int i=0;i<roster.Length;i++)roster[i]=roster[i].With(start:lobby.Seats[i].Start);
        return World(new ShoreRules(roster,41231,map:map));
    }

    private static void LostBuilders()
    {
        var map=new ShoreMap(ShoreLayout.Archipelago,ShoreScale.Grand,8);
        var (sim,field)=World(new ShoreRules(Roster(2,2),map:map));
        for(int n=0;n<1380;n++)sim.Tick();
        var home=map.Camp(0);
        var coast=map.Camp(0,0,25);
        Check(GridRoutes.Find(field,home.x,home.z,coast.x,coast.z)!=null &&
            sim.ConvertRange<24,"wild group beyond casting range");
        foreach(var p in sim.MyPeople.ToArray())sim.DamagePerson(p,p.Life,attacker:Tribe.Dakini);
        sim.StartWildmen(new[]{((float)coast.x,(float)coast.z)});
        Check(sim.TribePopulation(Tribe.Blue)==1 && sim.Leader.IsAlive,"lost all home builders");
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Hard),"take over ruins");
        bool walked=false;
        for(int t=0;t<5200 && !Rebuilt();t++)
        {
            sim.Tick();
            if(Math.Abs(sim.Leader.Z-home.z)>3)walked=true;
        }
        bool Rebuilt()=>sim.Dwellings.Any(h=>h.Tribe==Tribe.Blue && h.IsHouse && h.Complete);
        Check(walked && sim.StrategyOf(Tribe.Blue).casts>0 && Rebuilt(),
            $"last Shaman did not recruit and rebuild, pop={sim.TribePopulation(Tribe.Blue)} pos={sim.Leader.X},{sim.Leader.Z} spells={sim.StrategyOf(Tribe.Blue)}");
        Console.WriteLine($"A lone Shaman recruited beyond the home beach and built a house by {sim.TickNumber}.");
    }

    // A village with a school can train and build its own dock. A few
    // surviving workers back home must not strand the whole other camp.
    private static void IslandSchool()
    {
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8,false);
        var (sim,field)=World(new ShoreRules(Roster(2,2),41231,map:map));
        var origin=map.Camp(0);
        var beach=map.Camp(2);
        Check(GridRoutes.Find(field,origin.x,origin.z,beach.x,beach.z)==null,"school island has a land route");
        for(int i=0;i<1200;i++)sim.Tick();
        sim.StartWildmen(Array.Empty<(float,float)>());
        var crew=sim.MyPeople.Where(p=>p.Role==UnitRole.Brave && p.IsAlive).ToArray();
        Check(crew.Length==8,"island construction party");
        void Gather()
        {
            for(int i=0;i<crew.Length;i++)
            {
                sim.Orders.OrderStop(crew[i]);
                (crew[i].X,crew[i].Z)=map.Brave(2,i);
            }
        }
        DwellingSite Build(int model,int across,int inland)
        {
            Gather();
            var p=map.Camp(2,across,inland);
            var building=sim.Orders.PlaceSettlementPlan(Tribe.Blue,model,p.x,p.z,0);
            Check(building!=null,$"island plot {model} at {p} {sim.AssessSettlementPlan(Tribe.Blue,model,p.x,p.z,0).Reasons}");
            foreach(var worker in crew.Take(5))Check(sim.Orders.OrderBuild(worker,building),"island building order");
            for(int i=0;i<1800 && !building.Complete;i++)sim.Tick();
            Check(building.Complete,$"island building {model} still unfinished");
            return building;
        }
        Build(4,0,-6);
        var school=Build(7,4,-5).Construction;
        Gather();
        for(int i=0;i<3;i++)sim.PlacePicket(UnitRole.Brave,i,false,Tribe.Blue);
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Medium),"take over two settlements");
        sim.SetViewer(Tribe.Dakini);
        // Block this particular school, leaving the workers and the camp
        // centre connected. Then open the door and restore a full crew at home.
        int x=school.ApproachX,z=school.ApproachZ;
        Check(!field.Buildings.Contains(x,z),"school approach closed");
        field.Buildings.SetOccupied(x,z,x,z,true,4);
        Check(sim.ReviewVillage()==0,"a blocked school drew the planner away from home");
        field.Buildings.SetOccupied(x,z,x,z,false,4);
        (crew[0].X,crew[0].Z)=origin;
        Check(sim.ReviewVillage()==0,"a working home crew was abandoned");
        (crew[0].X,crew[0].Z)=map.Brave(2,0);
        sim.SetViewer(Tribe.Blue);
        Check(sim.Orders.OrderMove(crew[0],beach.x,beach.z) && sim.ReviewVillage()==0,
            "a busy worker counted towards the minimum of eight");
        Check(sim.Orders.OrderStop(crew[0]),"release the eighth worker");
        sim.SetViewer(Tribe.Dakini);
        var fields=crew.Select(p=>(p.X,p.Z)).ToArray();
        Check(sim.ReviewVillage()==2,"stranded the working school on the other island");
        Check(sim.TribalOrigin(Tribe.Blue)==origin && fields.SequenceEqual(crew.Select(p=>(p.X,p.Z))),
            "changing the planning centre moved the people or the rebirth site");
        int graduates=0;
        sim.SettlementTrained+=(old,fresh)=>{if(fresh.Tribe==Tribe.Blue && fresh.Role==UnitRole.Warrior)graduates++;};
        int start=sim.TickNumber;
        while(graduates==0 && sim.TickNumber<start+1200)sim.Tick();
        Check(graduates>0,"the reclaimed school did not graduate a Warrior");
        Console.WriteLine($"School island started training again, first Warrior after {sim.TickNumber-start} turns.");
    }

    private static void Refuge()
    {
        // Stranded survivors on a previously unclaimed island. Let the
        // steward take over after the landing. No ready-made structures.
        var map=new ShoreMap(ShoreLayout.Ocean,ShoreScale.Standard,8);
        var (sim,field)=World(new ShoreRules(Roster(2,2),41231,map:map));
        var origin=map.Camp(0);
        var land=map.Camp(2);
        Check(GridRoutes.Find(field,origin.x,origin.z,land.x,land.z)==null,"refuge needs a sea crossing");
        for(int i=0;i<1200;i++)sim.Tick();
        sim.StartWildmen(Array.Empty<(float,float)>());
        int moved=0;
        foreach(var p in sim.MyPeople.Where(p=>p.IsAlive && p.Role==UnitRole.Brave))
        {
            sim.Orders.OrderStop(p);
            (p.X,p.Z)=map.Brave(2,moved++);
        }
        Check(moved>=6,"missing landing party");
        var plot=map.Camp(2,-6,2);
        Check(sim.AssessSettlementPlan(Tribe.Blue,1,plot.x,plot.z,0).BlockedCells!=0,
            "unclaimed coast accepted a house");
        Check(sim.SetSteward(Tribe.Blue,ShorePlayer.Brutal),"take over the survivors");
        int tower=0,home=0;
        while(sim.TickNumber<6600 && home==0)
        {
            sim.Tick();
            foreach(var site in sim.Dwellings)
            {
                if(site.Tribe!=Tribe.Blue || !site.Complete || Math.Abs(site.X-land.x)>15 || Math.Abs(site.Z-land.z)>15)continue;
                if(site.Model==4 && tower==0)tower=sim.TickNumber;
                if(site.IsHouse)home=sim.TickNumber;
            }
        }
        Check(tower>0 && home>tower,$"stranded party built tower at {tower}, house at {home}");
        Check(sim.Shores[Tribe.Blue].Start==0 && sim.TribalOrigin(Tribe.Blue)==origin,
            "relocating workers moved the rebirth circle");
        Console.WriteLine($"Stranded Braves earned new land with a tower at {tower} and rebuilt at {home}.");

        // Keep the first refuge intact. When the crew comes home a
        // Boatyard on the old island cannot supply a ship at this dock.
        bool DockAt((int x,int z) coast)=>sim.Dwellings.Any(h=>h.Tribe==Tribe.Blue && h.IsBoatyard &&
            h.Complete && Math.Abs(h.X-coast.x)<19 && Math.Abs(h.Z-coast.z)<19);
        while(sim.TickNumber<8400 && !DockAt(land))sim.Tick();
        Check(DockAt(land) && !DockAt(origin),"the first refuge needs a working dock");
        int returning=0;
        foreach(var person in sim.MyPeople.Where(p=>p.IsAlive && p.Role==UnitRole.Brave).ToArray())
        {
            if(person.Sheltered)sim.Orders.ReleaseSettlementOccupant(person.Residence,person);
            sim.Orders.OrderStop(person);
            if(person.IsInsideHut || person.Boat!=null)continue;
            (person.X,person.Z)=map.Brave(0,returning++%EightShores.StartingBraves);
        }
        Check(returning>=5,$"{returning} crew returned to the original coast");
        int deadline=sim.TickNumber+7200;
        while(sim.TickNumber<deadline && !DockAt(origin))sim.Tick();
        Check(DockAt(origin) && DockAt(land),"an abandoned port blocked the new Boat Hut");
        Console.WriteLine($"A returning crew opened a second dock by turn {sim.TickNumber}.");
    }

    private static void DisplacedShipwright()
    {
        var (sim,_)=BusyPort();
        var enemy=Tribe.Dakini;
        sim.SetViewer(enemy);
        SimUnit sailor=null;
        for(int t=0;t<4500 && sailor==null;t++)
        {
            sim.Tick();
            sailor=sim.MyPeople.FirstOrDefault(p=>p.Residence?.IsBoatyard==true &&
                p.Source!=null && p.HasDestination && !p.Sheltered);
        }
        Check(sailor!=null && sim.SetSteward(enemy,ShorePlayer.Human),"wait for a shipwright fetching wood");
        var port=sailor.Residence;
        // Shipbuilding can start before the old scripted approach on turn
        // 1250. Take over when the worker reserves a tree, then walk into range.
        bool Close()
        {
            float dx=sim.Leader.X-sailor.X,dz=sim.Leader.Z-sailor.Z;
            return dx*dx+dz*dz<sim.BlastRange*sim.BlastRange;
        }
        int until=sim.TickNumber+300;
        if(!Close())
            Check(sim.OrderMove(sim.Leader,port.Construction.ApproachX,port.Construction.ApproachZ),"approach the boatyard");
        while(sim.TickNumber<until && (!Close() || sailor.Source==null || sailor.Sheltered || !sailor.HasDestination))
            sim.Tick();
        Check(sailor.Residence==port && sailor.Source!=null && sailor.HasDestination && !sailor.Sheltered &&
            port.BoatsLaunched==0,"worker still on the supply route");
        int started=sim.TickNumber;
        bool thrown=false;
        sim.BlastThrowStarted+=p=>{if(p==sailor)thrown=true;};
        Check(sim.CastBlast(sailor.X,sailor.Z),"displace a shipwright");
        while(sim.TickNumber<started+1500 && port.BoatsLaunched==0)sim.Tick();
        Check(thrown && sailor.IsAlive && port.BoatsLaunched>0,"shipwright lost the reserved tree after a throw");
    }

    private static void LandlockedPort()
    {
        var (sim,field)=BusyPort();
        var enemy=Tribe.Dakini;
        var origin=sim.Shores.Map.Camp(sim.Shores[enemy].Start);
        var goal=sim.Shores.Map.Camp(sim.Shores[Tribe.Blue].Start);
        var coast=new (int x,int z,int height)[19*17];
        int n=0;
        for(int row=-26;row<=-8;row++)
        for(int side=-8;side<=8;side++)
        {
            var p=sim.Shores.Map.Camp(sim.Shores[enemy].Start,side,row);
            coast[n++]=(p.x,p.z,field.GetHeight(p.x,p.z));
        }
        // Raise the beach beyond every legal dock in this camp. There
        // is still open sea between the two islands.
        for(int z=-26;z<=26;z++)
        for(int x=-26;x<=26;x++)
            field.SetHeight(origin.x+x,origin.z+z,192);
        Check(GridRoutes.Find(field,origin.x,origin.z,goal.x,goal.z)==null,"test coast touches the rival camp");
        sim.SetViewer(enemy);
        bool airborne=false,ashore=false;
        while(sim.TickNumber<10500 && !sim.SkirmishEnded && !ashore)
        {
            sim.Tick();
            if(sim.TickNumber%8!=0)continue;
            airborne|=sim.Boats.Any(v=>v.IsBalloon && v.Tribe==enemy && v.Passengers.Count==2 && v.Landing.Count>0);
            ashore=sim.MyPeople.Any(p=>p.IsAlive && p.Boat==null && !p.IsAirborne &&
                Math.Abs(p.X-goal.x)<10 && Math.Abs(p.Z-goal.z)<10);
        }
        Check(airborne && ashore,"no balloon landing from a landlocked camp");
        Console.WriteLine($"Balloon crossing reached the other island by {sim.TickNumber}.");

        // The first flight must not permanently rule out a full boat
        // crew if terrain changes make a dock possible again.
        foreach(var p in coast)field.SetHeight(p.x,p.z,p.height);
        bool Launched()=>sim.Dwellings.Any(h=>h.Tribe==enemy && h.IsBoatyard && h.BoatsLaunched>0);
        int until=sim.TickNumber+6500;
        while(sim.TickNumber<until && !sim.SkirmishEnded && !Launched())sim.Tick();
        Check(Launched(),$"airlift never resumed boat travel, turn {sim.TickNumber}, ended {sim.SkirmishEnded}");
        Console.WriteLine($"After the beach reopened, the village launched a boat by turn {sim.TickNumber}.");
    }

    private static void RebuildHarbour(bool ruins)
    {
        var (sim,field)=BusyPort();
        var enemy=Tribe.Dakini;
        var start=sim.Shores[enemy].Start;
        var map=sim.Shores.Map;
        DwellingSite Port()=>sim.Dwellings.FirstOrDefault(d=>d.Tribe==enemy && d.IsBoatyard && d.Complete && GridRoutes.WalkHeight(field,d.Construction.ApproachX,d.Construction.ApproachZ)>field.WaterHeight+1);
        while(sim.TickNumber<5000 && Port()==null)sim.Tick();
        var port=Port();
        Check(port!=null,"no opening Boat Hut");

        // Wash away the first beach. Even when the old structure survives,
        // the replacement must use a different coast and still launch.
        if(ruins)port.Walls.LoseWood(sim.TickNumber+1);
        else port.Walls.Collapse(sim.TickNumber+1);
        for(int across=-9;across<=9;across++)
        for(int inland=-15;inland<=-8;inland++)
        {
            var (x,z)=map.Camp(start,across,inland);
            field.SetHeight(x,z,field.WaterHeight);
        }
        Check(field.WalkHeight(port.Construction.ApproachX,port.Construction.ApproachZ)<=field.WaterHeight+1,
            "test beach must leave the old doorway underwater");
        Check(!ruins || !port.Walls.Destroyed,"expected a ruined dock");
        int loss=sim.TickNumber;
        DwellingSite replacement=null;
        while(sim.TickNumber<loss+8000 && !sim.SkirmishEnded)
        {
            sim.Tick();
            var yard=Port();
            if(yard==null || yard==port || yard.BoatsLaunched==0)continue;
            replacement=yard;
            break;
        }
        Check(replacement!=null && (port.X!=replacement.X || port.Z!=replacement.Z),"replacement Boat Hut never launched");
        Console.WriteLine($"Replacement Boat Hut (ruin {ruins}) at ({replacement.X},{replacement.Z}) launched by {sim.TickNumber}, lost ({port.X},{port.Z}) at {loss}.");
    }
}
