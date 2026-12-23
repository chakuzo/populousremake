using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class GroundSpellChecks
{
    private static void Check(bool value,string issue)
    {
        if (!value) throw new InvalidOperationException("Erosion / Earthquake: "+issue);
    }

    internal static void Run()
    {
        TerrainFootingChecks.Run();
        BurnPeople();
        CrossFaultedCoast();
        var rows=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","ground-spells-4752.csv"))
            .Skip(1).Select(s=>s.Split(',')).ToArray();
        foreach (var group in rows.GroupBy(r=>r[0]))
        {
            bool quake=group.Key=="pure-quake";
            var world=new Program.Field(64){CellNavigation=true};
            for (int z=0;z<64;z++)
            for (int x=0;x<64;x++)
            {
                int h=768;
                if (group.Key=="pure-peak" && x==32 && z==32) h+=384;
                if (group.Key=="pure-slope") h+=10*(x-32)+15*(z-32);
                if (group.Key=="pure-sea" && x>32) h=0;
                world.SetHeight(x,z,h);
            }
            var shaman=new SimUnit(UnitRole.Shaman,28,32,64);
            var spell=new GroundSpellCast(quake?14:10,world,shaman,32,32,0,4752);
            int total=0,worst=0,count=0;
            for (int age=0;age<=64;age++)
            {
                spell.AdvanceGround(world,spell.ImpactTurn+age);
                if (quake && age<60) Check(world.GetHeight(32,32)==768 && spell.Rupture.Count==0,"early rupture");
                foreach (var r in group.Where(r=>int.Parse(r[1])==age))
                {
                    int x=int.Parse(r[2]),z=int.Parse(r[3]);
                    // Rotate/reflect the measured southward fault into the remake's seeded side.
                    // Negative directions exclude the origin row, so compare the interior of the semicircle.
                    if (quake)
                    {
                        if (z==0 && (spell.Side==0 || spell.Side==2)) continue;
                        if (spell.Side==0) (x,z)=(-z,x);
                        else if (spell.Side==1) (x,z)=(z,x);
                        else if (spell.Side==2) z=-z;
                    }
                    int error=Math.Abs(int.Parse(r[4])-world.GetHeight(32+x,32+z));
                    total+=error;worst=Math.Max(worst,error);count++;
                }
            }
            float mean=total/(float)count;
            Console.WriteLine($"{group.Key}: mean absolute vertex error {mean:F2}, max {worst}, samples {count}.");
            if (quake) Check(worst<=1,"native rupture radius, depth and half-plane");
            else if (group.Key=="pure-peak") Check(worst<25 && Math.Abs(world.GetHeight(32,32)-772)<10,"isolated native peak");
            else if (group.Key=="pure-slope") Check(mean<24,"native eroded slope");
            else Check(mean<88,"native disappearing coast");
        }

        var field=new Program.Field(64);
        for (int z=0;z<64;z++)
        for (int x=0;x<64;x++) field.SetHeight(x,z,320);
        var sim=IslandSimulation.CreateFourTribeMatch(field,60,32,new[]{(60f,33f)},
            new[]{(Tribe.Matak,UnitRole.Shaman,26,32),(Tribe.Matak,UnitRole.Brave,24,31)},4752);
        sim.SetSpellCharging(2,false);sim.SetSpellCharging(17,false);
        Check(sim.SetSpellCharging(10,true) && sim.SetSpellCharging(14,true),"charge controls");
        while ((sim.SpellShots(10)==0 || sim.SpellShots(14)==0) && sim.TickNumber<40000) sim.Tick();
        Check(Math.Abs(sim.GroundSpellRange*512-4288)<.01f,"range on the original 320-altitude opening");
        foreach (int m in new[]{10,14})
        {
            Check(sim.CheckGroundSpellTarget(m,60+4288/512f,32)==IslandSimulation.CastTarget.Available &&
                  sim.CheckGroundSpellTarget(m,60+4289/512f,32)==IslandSimulation.CastTarget.OutOfRange,"wrapped boundary");
            int before=sim.SpellShots(m);
            GroundSpellCast cast=null;
            var victim=sim.Braves[0];
            int smoke=0;
            sim.GroundSpellStarted+=OnCast;
            if (m==14)
            {
                sim.StartBuildingAttacks(new[]{(3,1,32),(3,14,32)},4752);
                victim.SetLife(4000);
                victim.X=1;victim.Z=32;
            }
            Check(sim.CastGroundSpell(m,1,32) && sim.IsShamanCasting && !sim.CastGroundSpell(m,2,32),"single cast hand");
            for (int i=0;i<150;i++)
            {
                sim.Tick();
                if (m!=14) continue;
                int age=sim.TickNumber-cast.ImpactTurn;
                if (age==60) Check(victim.Life==4000 && victim.GroundFire==null,"untouched on the rupture turn");
                if (age==61) Check(victim.Life==4000 && victim.GroundFire==cast.Fire,"one-turn-delayed ignition");
                if (age==62) Check(victim.Life>=3969 && victim.Life<=3973 && (victim.X!=1 || victim.Z!=32),"31 damage and fleeing on the next turn");
                if (age==64) Check(sim.DakiniBuildings[0].Destroyed && sim.DakiniBuildings[1].Wood==300,"wall broken in the fault, distant wall intact");
                if (age==132) Check(smoke==71 && Math.Abs(victim.Life-1835)<=4,"71 damage and smoke updates in the held-out boosted-life Brave");
            }
            sim.GroundSpellStarted-=OnCast;
            Check(!sim.IsShamanCasting && sim.SpellShots(m)==before-1,"single delayed shot consumption");
            if (m==10) Check(field.GetHeight(1,32)==320,"Erosion changed uniform land");

            void OnCast(GroundSpellCast active)
            {
                cast=active;
                active.Fire.FireStep+=(person,turn)=>{if (person==victim) smoke++;};
            }
        }
        Check(sim.ScorchedGround.Count==20 && sim.ScorchedGround.All(c=>sim.IsScorched(c.Key%64,c.Key/64)),"fault heat / building exclusion");
        Check((sim.AssessSettlementPlan(Tribe.Blue,1,1,32,0).Reasons&HutPlacementReason.Scorched)!=0,"building rejected on damaged ground");
        var damaged=sim.ScorchedGround.Values.First();
        Check(damaged.HotUntil-damaged.HotFrom==12 && damaged.FertileAt%16==0,"native lava display and fertility clocks");
        while(sim.TickNumber<damaged.FertileAt-1) sim.Tick();
        Check(sim.IsScorched(1,32),"native damaged-land restriction ended early");
        sim.Tick();
        Check(sim.ScorchedGround.Count==0 && (sim.AssessSettlementPlan(Tribe.Blue,1,1,32,0).Reasons&HutPlacementReason.Scorched)==0,
            "stale placement restriction after the ground became fertile");
        Console.WriteLine("Both casts passed the measured 4,288-unit range and wrapped aim. The fault broke the intersecting house, burned a fleeing Brave for 71 turns and prevented rebuilding across its two-cell-wide strip.");
    }

    private static void CrossFaultedCoast()
    {
        const int cx=32,cz=32;
        var field=new Program.Field(64){CellNavigation=true};
        for(int z=0;z<64;z++)
        for(int x=0;x<64;x++)
        {
            int height=z<=cz+5 ? 384 : 0;
            if(z==cz+6 && x>=cx) height=1;
            if(z>=cz+8 && z<=cz+10 && x>=cx-6 && x<=cx-1) height=90;
            field.SetHeight(x,z,height);
        }
        TerrainSurface.PrepareCoast(field);
        var sim=IslandSimulation.CreateFourTribeMatch(field,cx-1,cz+7,new[]{(5f,5f)},
            Array.Empty<(Tribe,UnitRole,int,int)>(),4752);
        var shaman=sim.Shaman;
        var fault=new GroundSpellCast(14,field,shaman,cx,cz,0,1);
        Check(fault.Side==0,"coast control requires a western fault");
        Check(field.GetHeight(cx-1,cz+6)==1 && field.GetHeight(cx-1,cz+7)==1,"initial coastal fringe");
        fault.AdvanceGround(field,fault.ImpactTurn+60);
        Check(fault.Rupture.Any(c=>c.x==cx-1 && c.z==cz+6) && fault.Rupture.Any(c=>c.x==cx-1 && c.z==cz+7),
            "western fault missed the measured fringe");
        Check(field.GetHeight(cx-1,cz+6)==1 && field.GetHeight(cx-1,cz+7)==1 && field.GetHeight(cx,cz+10)==0,
            "earthquake coastal fringe and open water");
        shaman.X=cx-1-4f/512;shaman.Z=cz+7-219f/512;
        shaman.FacingX=0;shaman.FacingZ=-1;
        Check(sim.Orders.OrderMove(shaman,cx-2,cz+5),"walk across the faulted coast");
        for(int i=0;i<128 && shaman.HasDestination;i++)sim.Tick();
        Check(shaman.IsAlive && !shaman.IsDrowning && !shaman.HasDestination &&
            Math.Abs(shaman.X-(cx-2))<.5f && Math.Abs(shaman.Z-(cz+5))<.5f,
            $"Shaman stalled at ({shaman.X},{shaman.Z}) on the faulted coast");
    }

    private static void BurnPeople()
    {
        var field=new Program.Field(64);
        for(int z=0;z<64;z++)
        for(int x=0;x<64;x++) field.SetHeight(x,z,320);
        var sim=IslandSimulation.CreateFourTribeMatch(field,4,4,new[]{(5f,4f)},new[]{
            (Tribe.Matak,UnitRole.Brave,29,32),(Tribe.Matak,UnitRole.Warrior,31,32),
            (Tribe.Matak,UnitRole.Preacher,33,32),(Tribe.Matak,UnitRole.Spy,35,32),
            (Tribe.Matak,UnitRole.Firewarrior,37,32),(Tribe.Matak,UnitRole.Shaman,39,32)},4752);
        var source=new GroundFireSource(Tribe.Blue);
        int[] damage={31,56,34,18,21,62}, recovery={4,6,4,4,6,32};
        for (int i=0;i<sim.Enemies.Count;i++)
        {
            var person=sim.Enemies[i];
            person.SetLife(4000);
            Check(sim.IgnitePerson(person,source),"open-ground ignition for "+person.Role);
        }
        for (int turn=0;turn<16;turn++) sim.Tick();
        for (int i=0;i<sim.Enemies.Count;i++)
        {
            var person=sim.Enemies[i];
            int total=4000-person.Life;
            Check(total==16*damage[i]-2*recovery[i],$"{person.Role} lost {total} life in sixteen burn turns");
        }
    }
}
