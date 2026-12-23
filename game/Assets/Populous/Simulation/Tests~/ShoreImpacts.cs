using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Impacts()
    {
        // Start past the opening so none of these results depends on the ritual.
        var (sim,field)=World(new ShoreRules(Roster(2,2)));
        for(int i=0;i<90;i++)sim.Tick();
        var centre=ShoreMap.Classic.Camp(0,0,6);
        var inside=(centre.x+2.62f,centre.z+.37f);
        var corner=(centre.x+2.12f,centre.z+2.12f);
        sim.StartWildmen(new[]{inside,corner});
        sim.GrantHeadShot(17);
        Check(sim.Orders.CastSpell(17,centre.x,centre.z),"convert the edge of a disc");
        for(int t=0;t<70;t++)
        {
            (sim.Wildmen[0].X,sim.Wildmen[0].Z)=inside;
            (sim.Wildmen[1].X,sim.Wildmen[1].Z)=corner;
            sim.Tick();
        }
        Check(!sim.Wildmen[0].IsWild && sim.Wildmen[1].IsWild,"Convert still has square corners");
        Console.WriteLine("Convert recruited at 2.65, skipped the diagonal at 3.00.");

        int impact=-1;
        sim.LightningStarted+=s=>impact=s.ImpactTurn;
        var red=sim.LeaderOf(Tribe.Dakini);
        sim.GrantHeadShot(3);
        Check(sim.Orders.CastSpell(3,centre.x,centre.z),"cast lightning at the running target");
        while(sim.TickNumber<impact-4)sim.Tick();
        red.X=centre.x+.72f;red.Z=centre.z+.33f;
        sim.SetViewer(Tribe.Dakini);
        Check(sim.Orders.OrderMove(red,centre.x+4,centre.z),"running target starts moving");
        var fringe=sim.MyPeople[2];
        sim.SetViewer(Tribe.Blue);
        fringe.X=centre.x+1.78f;fringe.Z=centre.z+.1f;
        while(sim.TickNumber<impact+5)sim.Tick();
        Check(!red.IsAlive && red.LightningDraw>=0 && fringe.IsAlive,"Lightning core or fringe");
        Console.WriteLine("Moving Shaman struck outside the central cell. Nearby Brave survived.");

        var (practice,_)=World(new ShoreRules(Roster(2),training:true));
        for(int i=0;i<75;i++)practice.Tick();
        var tower=practice.Dwellings.First(d=>d.Tribe==Tribe.Blue && d.Model==4);
        var sentry=tower.Garrison;
        Check(sentry!=null && sentry.InGuardTower,"occupied tower");
        Check(practice.Orders.CastSpell(3,tower.X+.78f,tower.Z-.4f),"aim near the top of the tower");
        for(int i=0;i<34;i++)practice.Tick();
        Check(!sentry.IsAlive && tower.Walls.BurnStartTurn>75,"tower ignition and casualty");
        var temple=practice.Dwellings.First(d=>d.Tribe==Tribe.Blue && d.Model==5);
        var roof=temple.Walls;
        int tears=0,crashes=0,last=5;
        practice.WindLayerLost+=(wall,layer)=>
        {
            if(wall!=roof)return;
            Check(layer<last && wall.LiftedBy(layer,practice.TickNumber)!=null,"cue without a new torn layer");
            last=layer;
            if(wall.Destroyed)crashes++;else tears++;
        };
        Check(practice.Orders.CastSpell(4,temple.X,temple.Z),"cast centred whirlwind");
        int start=practice.TickNumber;
        while(practice.TickNumber<start+112 && !roof.Destroyed)practice.Tick();
        Check(roof.Destroyed,"full cyclone failed to strip temple, "+roof.Wood);
        Check(tears>=3 && crashes==1,"missing or doubled layer and collapse cues");
        Console.WriteLine($"Tower burned with guard lost. Cyclone tore down temple in {practice.TickNumber-start} turns.");

        var (rain,_)=World(new ShoreRules(Roster(2,2)));
        for(int i=0;i<48;i++)rain.Tick();
        FireDisasterCast storm=null;
        rain.FireDisasterStarted+=cast=>storm=cast;
        rain.GrantHeadShot(8);
        Check(rain.Orders.CastSpell(8,centre.x,centre.z),"storm order");
        var shaman=rain.LeaderOf(Tribe.Dakini);
        shaman.X=centre.x+1.22f;shaman.Z=centre.z+.52f;
        while(rain.TickNumber<storm.ImpactTurn+10)rain.Tick();
        Check(!shaman.IsAlive,"first firestone missed point-blank target");
        while(rain.TickNumber<storm.ImpactTurn+220)rain.Tick();
        double[] radii=storm.Meteors.Select(m=>Math.Sqrt(Math.Pow(m.X-centre.x,2)+Math.Pow(m.Z-centre.z,2))).ToArray();
        Check(radii[0]==0 && radii.Max()<=FireDisasterCast.StormRadius && radii.Count(r=>r>4)>=16,
            "storm spread or core");
        Console.WriteLine($"Firestorm had {radii.Length} impacts, {radii.Count(r=>r>4)} outside radius four. Max {radii.Max():F2}.");

        // A sloped face has enough land on either side. The grade must still
        // stop an uphill order until the centre has been reshaped into a ramp.
        var cliff=new Program.Field(32){CellNavigation=true};
        for(int z=0;z<32;z++)for(int x=0;x<32;x++)cliff.SetHeight(x,z,x>=16?384:96);
        Check(GridRoutes.Find(cliff,10,8,19,8)==null,"creeping up a sheer cliff");
        for(int z=6;z<=10;z++)for(int x=14;x<=17;x++)cliff.SetHeight(x,z,96+(x-14)*96);
        Check(GridRoutes.Find(cliff,10,8,19,8)!=null,"graded crossing still blocked");
        Console.WriteLine("Climb blocked on a 288-unit rock face. A graded crossing opened the route.");
    }

    private static void Rebirth()
    {
        // A Shaman killed in flight can lose her throw before it reaches
        // the ground. Rebirth must not depend on a later landing callback.
        foreach(var owner in new[]{Tribe.Blue,Tribe.Dakini})
        {
            var (game,_)=World(new ShoreRules(Roster(2,2)));
            for(int i=0;i<60;i++)game.Tick();
            game.SetViewer(owner);
            var leader=game.LeaderOf(owner);
            leader.IsAirborne=true;
            leader.AirHeight=2;
            leader.AirDraw=488;
            game.DamagePerson(leader,leader.Life);
            int returned=game.ShamanReturnTurn??-1;
            Check(returned>game.TickNumber,"missing airborne return");
            while(game.TickNumber<returned)game.Tick();
            var to=game.Shores.Map.Camp(game.Shores[owner].Start,1,2);
            Check(leader.IsAlive && !leader.IsAirborne && leader.AirHeight==0 && leader.AirDraw<0 &&
                game.Orders.OrderMove(leader,to.x,to.z),$"{owner} returned from flight unable to move");
        }
        var (sim,field)=World(new ShoreRules(Roster(3,3)));
        var home=ShoreMap.Classic.Camp(0);
        var seen=new List<IslandReport>();
        sim.Report+=seen.Add;
        for(int t=0;t<150;t++)sim.Tick();
        sim.Orders.SetAllSpellCharging(false,false);
        int old=field.GetHeight(home.x,home.z);
        sim.GrantHeadShot(11);
        Check(sim.Orders.CastSpell(11,home.x,home.z),"swamp on own circle");
        int Stored()=>Enumerable.Range(2,20).Sum(id=>sim.SpellChargeBalance(id).mana);
        int before=Stored();
        while(sim.TickNumber<220 && sim.Shaman.IsAlive)sim.Tick();
        sim.Tick();
        var death=seen.Single(r=>r.Kind==IslandEvent.Shaman);
        Check(!sim.Shaman.IsAlive && !death.Victor.HasValue && death.Mana==0 && Stored()==before,
            $"self-inflicted death redirected mana {before} -> {Stored()}");
        int back=sim.ShamanReturnTurn??-1;
        Check(back>400 && sim.Hazards.Count>0,"swamp left for the return");
        while(sim.TickNumber<back-5)sim.Tick();
        var rival=sim.LeaderOf(Tribe.Dakini);
        var friend=sim.MyPeople.Last(p=>p.IsAlive);
        field.SetHeight(home.x,home.z,old+350);
        while(sim.TickNumber<back-1)sim.Tick();
        rival.X=home.x+2.8f;rival.Z=home.z;
        friend.X=home.x-2.8f;friend.Z=home.z;
        sim.Tick();
        Check(sim.Shaman.IsAlive && !rival.IsAlive && friend.IsAlive,"return blast ignored allegiances");
        Check(field.GetHeight(home.x,home.z)==old && !sim.Hazards.Any(),"circle restoration left hazards");
        for(int i=0;i<40;i++)sim.Tick();
        Check(sim.Shaman.IsAlive,"repeated swamp death");
        Console.WriteLine($"No mana transferred on self-swamp. Rebirth at {back} cleared ground, hazard and intruder, spared friendly.");
    }
}
