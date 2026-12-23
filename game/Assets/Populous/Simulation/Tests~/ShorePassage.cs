using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void RaiderAtDoor()
    {
        var (sim,field)=World(new ShoreRules(Roster(2),training:true));
        sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        var home=sim.Dwellings.First(d=>d.Tribe==Tribe.Blue && d.IsHouse);
        var door=home.Construction;
        var (dx,dz)=TrainingHut.Facing(home.Orientation,true);
        var rally=ShoreMap.Classic.Camp(6);
        var guard=sim.MyPeople.First(p=>p.Role==UnitRole.Warrior);
        foreach(var p in sim.MyPeople.Append(sim.MyShaman))
        {
            if(p.Sheltered)sim.Orders.ReleaseSettlementOccupant(p.Residence,p);
            if(p.IsInsideHut)continue;
            sim.Orders.OrderStop(p);
            (p.X,p.Z)=rally;
        }
        var raider=sim.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior);
        sim.SetViewer(Tribe.Dakini);
        sim.Orders.OrderStop(raider);
        (raider.X,raider.Z)=(door.ApproachX+dx,door.ApproachZ+dz);
        Check(sim.OrderBuildingAttack(raider,home.Walls),"Warrior cannot approach open house");
        int knocks=0;
        sim.BuildingSound+=(wall,_)=>{if(wall==home.Walls)knocks++;};
        raider.IsInvisible=true;
        for(int t=0;t<90 && !raider.HittingBuilding;t++)sim.Tick();
        Check(raider.HittingBuilding && raider.GoalX==door.ApproachX && raider.GoalZ==door.ApproachZ &&
            field.Buildings.Contains(GridRoutes.Nearest(raider.X,field.Size),GridRoutes.Nearest(raider.Z,field.Size)),
            "Warrior did not reach the wall via the door");
        Check(!raider.IsInvisible,"attacker stayed invisible at the wall");
        for(int i=0;i<15;i++)sim.Tick();
        Check(knocks is >0 and <4,"tie roof impacts to blows");
        int before=knocks;
        // In a team game on Narrow Straits a Warrior abandoned the wall
        // to fight at the same doorway he had just walked through.
        (guard.X,guard.Z)=(door.ApproachX,door.ApproachZ);
        Check(sim.OrderTribalAttack(raider,guard),"Warrior cannot change target at the door");
        for(int t=0;t<60 && !raider.InCombat;t++)sim.Tick();
        Check(raider.InCombat && raider.AttackTarget==guard,"remembered arrival left the raider fighting from inside the house");
        for(int i=0;i<5;i++)sim.Tick();
        Check(knocks==before && home.Walls.RockTurns==0,"roof still signalling after the raider turned away");
    }

    private static void HouseExits()
    {
        // All normal frontages, including wrapped plots and three different
        // interior paths. Open a side, completely isolate the home, restore it.
        const int n=24;
        for(int q=0;q<4;q++)
        for(int style=0;style<3;style++)
        {
            var f=new Program.Field(n){CellNavigation=true};
            for(int x=0;x<n;x++)
            for(int z=0;z<n;z++)f.SetHeight(x,z,256);
            var h=new TrainingHut(f,0,0,q,0,dwellingVariant:style,model:1);
            var front=(h.ApproachX,h.ApproachZ,h.ExitX,h.ExitZ);
            f.Buildings.SetOccupied(0,0,h.ApproachX,h.ApproachZ,true,1,q);
            void Block(int side,bool closed)
            {
                var (dx,dz)=TrainingHut.Facing((q+side)&3,true);
                for(int i=-1;i<=1;i++)
                    f.Buildings.SetOccupied(GridRoutes.Wrap(2*dx-i*dz,n),GridRoutes.Wrap(2*dz+i*dx,n),0,0,closed,4);
            }
            void CheckExit(bool original)
            {
                h.RefreshHouseDoor(f);
                int x=0,z=0;
                Check(!h.SealedHouse && f.Buildings.Redirect(ref x,ref z) &&
                    (x,z)==(h.ApproachX,h.ApproachZ) && GridRoutes.OpensToStreet(f,x,z) &&
                    GridRoutes.Nearest(h.ExitX,n)==x && GridRoutes.Nearest(h.ExitZ,n)==z &&
                    ((x,z,h.ExitX,h.ExitZ)==front)==original,"wrong house approach after ground or plot change");
                uint version=f.Buildings.Revision;
                h.RefreshHouseDoor(f);
                Check(f.Buildings.Revision==version,"unchanged door invalidated routes");
            }
            CheckExit(true);
            Block(0,true);
            CheckExit(false);
            for(int i=1;i<4;i++)Block(i,true);
            h.RefreshHouseDoor(f);
            Check(h.SealedHouse,"blocked house still growing");
            for(int i=0;i<4;i++)Block(i,false);
            CheckExit(true);
            void Shore(int height)
            {
                for(int x=0;x<=1;x++)
                for(int z=0;z<=1;z++)
                    f.SetHeight((front.ApproachX+x)%n,(front.ApproachZ+z)%n,height);
            }
            Shore(0);
            CheckExit(false);
            Shore(256);
            CheckExit(true);
        }
        Console.WriteLine("House doors passed all four rotations, three floor plans, flooded entrances and restored paths.");
    }

    private static void WaterEdges()
    {
        // Rebuild the masks independently after editing a coast across the seam.
        const int n=16;
        var f=new Program.Field(n){CellNavigation=true};
        int crossed=0,blocked=0;
        foreach(int height in new[]{0,72,0})
        {
            foreach(var (x,z) in new[]{(15,15),(1,2),(4,1),(6,4),(1,9),(9,9),(11,6),(14,11)})
                f.SetHeight(x,z,height);
            for(int z=0;z<n;z++)
            for(int x=0;x<n;x++)
            {
                Check(f.ShoreMask(x,z)==TerrainSurface.MeasureShore(f,x,z),"stale coast after a terrain edit");
                for(int dz=-1;dz<=1;dz++)
                for(int dx=-1;dx<=1;dx++)
                {
                    if(dx==0 && dz==0)continue;
                    bool wet=true;
                    for(int t=0;t<=8;t++)
                        wet&=!TerrainSurface.BoatOnLand(f,x+dx*t/8f,z+dz*t/8f);
                    int nx=GridRoutes.Wrap(x+dx,n),nz=GridRoutes.Wrap(z+dz,n);
                    Check(TerrainSurface.OpenWaterEdge(f,x,z,nx,nz)==wet,"route disagrees with the hull");
                    if(wet)crossed++;
                    else if(!TerrainSurface.BoatOnLand(f,x,z) && !TerrainSurface.BoatOnLand(f,nx,nz))blocked++;
                }
            }
        }
        Check(crossed>0 && blocked>0,"coast fixture lacked a dry lip");

        var (sim,field)=World(new ShoreRules(Roster(2,2)));
        for(int t=0;t<70;t++)sim.Tick();
        // Two small headlands leave both centres open, with a dry edge
        // between them. It must be possible to sail the long way round.
        const int a=10,b=10;
        for(int x=0;x<22;x++)
        for(int z=0;z<22;z++)field.SetHeight(x,z,0);
        void Spit(int height)
        {
            field.SetHeight(a,b-1,height);
            field.SetHeight(a+2,b+2,height);
        }
        var boat=sim.LaunchVehicle(Tribe.Blue,1,a,b);
        var pilot=sim.MyPeople.First(p=>p.Role==UnitRole.Brave);
        boat.Embark(pilot);
        pilot.Boat=boat;
        void Sail(int target)
        {
            for(int t=0;t<300 && boat.Route!=null;t++)
            {
                float x=boat.X,z=boat.Z;
                sim.Tick();
                Check(!boat.Stranded && pilot.Boat==boat && !TerrainSurface.BoatOnLand(field,boat.X,boat.Z) &&
                    SquaredGap(x,z,boat.X,boat.Z)<.05f,"boat jumped or ran aground");
            }
            Check(boat.X==target && boat.Z==b && boat.Route==null,"boat never reached the requested berth");
        }
        Spit(80);
        Check(sim.OrderBoatMove(boat,a+1,b) && boat.Route.Count>1,"dry edge offered as a shortcut");
        Sail(a+1);
        Spit(0);
        Check(sim.OrderBoatMove(boat,a,b) && boat.Route.Count==1,"reopened channel ignored");
        for(int t=0;t<4;t++)sim.Tick();
        Check(boat.X>a+.75f && boat.X<a+1,"expected a moving hull just before the lip");
        Spit(80);
        Sail(a);
        // Land raised under a hull still strands it. A route correction must
        // never grant immunity to a spell already touching the boat.
        field.SetHeight(a,b,80);
        sim.Tick();
        Check(boat.Stranded && pilot.Boat!=boat,"raised land under a hull failed to strand it");
        Console.WriteLine($"Boats passed {crossed} clear crossings and rejected {blocked} hidden shoals. Rerouting, reopening and grounding passed.");
    }
}
