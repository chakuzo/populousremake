using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Geography(int runs)
    {
        var issues=new List<string>();
        int count=0,starts=0,bridges=0;
        foreach(ShoreLayout layout in Enum.GetValues(typeof(ShoreLayout)))
        foreach(ShoreScale scale in Enum.GetValues(typeof(ShoreScale)))
        foreach(int capacity in new[]{4,6,8})
        for(int sample=0;sample<runs;sample++)
        {
            var design=new ShoreMap(layout,scale,capacity,totems:sample%2==0);
            int seed=sample==0? ShoreRules.StandardSeed : sample*73331%999999+1;
            string description=$"{layout} {design.Size}/{capacity} #{seed}";
            var lobby=new ShoreLobby("Captain",true);
            lobby.SetMap(design,true);
            lobby.Seed=seed;
            for(int i=1;i<capacity;i++)Check(lobby.Slot(i,ShorePlayer.Hard,true),"opening CPU seat");
            Check(capacity==8 || !lobby.Slot(capacity,ShorePlayer.Hard,true),"unavailable map seat");
            for(int sides=0;sides<=4;sides++)
            {
                if(sides==1)continue;
                lobby.Arrange(sides);
                var frozen=lobby.Freeze();
                Check(frozen.ActiveCount==capacity && frozen.Map.Equals(design),"roster capacity");
            }
            using var bytes=new MemoryStream();
            using var writer=new BinaryWriter(bytes);
            ShorePackets.WriteLobby(writer,lobby);
            bytes.Position=0;
            var copy=ShorePackets.ReadLobby(new BinaryReader(bytes));
            Check(copy.Map.Equals(design) && copy.Seed==seed && bytes.Position==bytes.Length,"map packet");
            var plan=new EightShores(seed,design);
            var field=new Program.Field(design.Size){CellNavigation=true};
            plan.Raise(field);
            var sim=IslandSimulation.CreateShores(field,plan,copy.Freeze());
            count++;
            void Report(bool pass,string reason)
            {
                if(!pass)issues.Add(description+" "+reason);
            }
            var trees=new HashSet<(int,int)>();
            foreach(var t in plan.Groves)Report(trees.Add((t.x,t.z)) && field.WalkHeight(t.x,t.z)>22,"tree "+t);
            foreach(var p in plan.Wanderers)Report(!trees.Contains(p) && field.WalkHeight(p.x,p.z)>22,"wild "+p);
            Report(plan.Wanderers.Count>=capacity*8,"scattered wild population");
            for(int i=0;i<capacity;i++)
            {
                starts++;
                var seat=(Tribe)i;
                int start=sim.Shores[i].Start;
                var home=design.Camp(start);
                var next=design.Camp((start+1)%capacity);
                sim.SetViewer(seat);
                Report(field.WalkHeight(home.x,home.z)==EightShores.HomeAltitude,"uneven home "+start);
                bool dock=false;
                int sites=0;
                for(int z=-12;z<=7;z++)for(int x=-7;x<=7;x++)
                {
                    var p=design.Camp(start,x,z);
                    if(z<=-9 && !dock && sim.AssessSettlementPlan(seat,13,p.x,p.z,design.Seaward(start)).BlockedCells==0)
                        dock=true;
                    if(z>=-7 && sim.AssessSettlementPlan(seat,1,p.x,p.z,0).BlockedCells==0)sites++;
                }
                Report(dock,"blocked port "+start);
                Report(sites>=90,"too few home plots "+sites);
                var reach=new GridRoutes.Reach(field);
                bool Connected((int x,int z) goal)=>reach.From(home.x,home.z,goal.x,goal.z);
                var angel=design.Shrine(13);
                var volcano=design.Shrine(16);
                bool left=Connected(angel),right=Connected(volcano);
                if(design.Totems)
                {
                    double Distance((int x,int z) p)=>Math.Sqrt((p.x-home.x)*(p.x-home.x)+(p.z-home.z)*(p.z-home.z));
                    double d1=Distance(angel)/design.Radius,d2=Distance(volcano)/design.Radius;
                    Report(Math.Min(d1,d2)>.73 && Math.Max(d1,d2)<1.27,"remote objective imbalance "+start);
                    Report(Math.Abs(d1+d2-2)<.08,"combined totem distance "+start);
                    Report(volcano.x-angel.x>=design.Radius*.34,"adjacent totems");
                    Report(field.WalkHeight(angel.x,angel.z)>140 && field.WalkHeight(volcano.x,volcano.z)>140,"wet totem");
                }
                else
                {
                    Report(sim.AngelHead==null && sim.VolcanoHead==null,"disabled totem");
                    if(design.SeaTotems)Report(field.WalkHeight(angel.x,angel.z)==0 && field.WalkHeight(volcano.x,volcano.z)==0,"orphaned islet");
                }
                if(design.SeaTotems || layout==ShoreLayout.Straits)
                {
                    Report(!left && !right,$"land crossing to shrine {start} left {left}, right {right}");
                    for(int j=0;j<capacity;j++)
                        if(j!=start)Report(Connected(design.Camp(j))==(design.Island(start)==design.Island(j)),$"wrong island connection {start} to {j}");
                }
                else if(layout==ShoreLayout.Rift)
                    Report(left!=right && left==(home.x<design.Centre),$"split coast {start} home {home}, left {left}, right {right}");
                else Report(left && right && Connected(next),"broken path "+start);
                if(layout==ShoreLayout.Straits)
                {
                    var delta=design.Offset(start);
                    float x=design.Centre+delta.x*.48f,z=design.Centre+delta.z*.48f;
                    float ux=delta.x/(float)design.Radius,uz=delta.z/(float)design.Radius;
                    sim.Leader.X=x+ux*3.95f;sim.Leader.Z=z+uz*3.95f;
                    sim.GrantHeadShot(12);
                    bool cast=sim.Orders.CastSpell(12,x-ux*3.95f,z-uz*3.95f);
                    Report(cast,"no bridge "+start+" at range "+sim.LandBridgeRange);
                    if(cast)bridges++;
                }
            }
            if(design.SeaTotems && design.Totems)
            {
                var a=design.Shrine(13);
                var b=design.Shrine(16);
                Report(GridRoutes.Find(field,a.x,a.z,b.x,b.z)==null,"shared totem island");
            }
            if(layout==ShoreLayout.Highlands)
            {
                var summit=design.Mesa;
                var valley=(x:summit.x,z:summit.z+design.MesaRadius+4);
                var camp=design.Camp(0);
                bool Route((int x,int z) p)=>GridRoutes.Find(field,camp.x,camp.z,p.x,p.z)!=null;
                Report(Route(valley) && !Route(summit),"unprotected mountain");
                sim.SetViewer(Tribe.Blue);
                sim.Leader.X=valley.x;sim.Leader.Z=valley.z;
                sim.GrantHeadShot(12);
                bool cast=sim.Orders.CastSpell(12,valley.x,valley.z-8);
                for(int t=0;t<90;t++)sim.Tick();
                Report(cast && Route(summit),"no bridge to summit");
            }
            if(layout==ShoreLayout.Straits)
            {
                for(int t=0;t<90;t++)sim.Tick();
                for(int i=0;i<capacity;i++)
                {
                    var h=design.Camp(i);
                    var target=design.Shrine(13);
                    Report(GridRoutes.Find(field,h.x,h.z,target.x,target.z)!=null,"bridge failed "+i);
                }
            }
        }
        Console.WriteLine($"Generated {count} maps and checked {starts} starts, {bridges} single-spell crossings.");
        if(Environment.GetEnvironmentVariable("SHORE_DIAGNOSTICS")=="1")foreach(string issue in issues)Console.WriteLine(issue);
        foreach(var group in issues.GroupBy(error=>error.Split(' ')[0]+" "+error.Split(' ')[3]))
            Console.WriteLine(group.Count()+" "+group.First());
        Check(issues.Count==0,"map errors "+issues.Count);
    }
}
