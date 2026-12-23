using System;
using PopulousRemake;

internal static class DeckSpellChecks
{
    private static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException("Deck spell: "+message);
    }

    internal static void Run()
    {
        foreach(int model in new[]{3,4,5,6,7,8,9,10,11,13,14,15,16,17,18,19,20,21})
        {
            foreach(bool tower in new[]{false,true}) Cast(model,tower);
        }
        Cast(12,true);
        Console.WriteLine("Eighteen spell runes launched from the occupied tower deck and the moving balloon at release.");
    }

    private static void Cast(int model,bool tower)
    {
        var field=new Program.Field(64);
        for(int z=0;z<64;z++)
            for(int x=0;x<64;x++) field.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(field,18,18,new[]{(14f,17f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,41,40),(Tribe.Dakini,UnitRole.Brave,40,42)},4752);
        sim.StartWildmen(Array.Empty<(float,float)>());
        var shaman=sim.Shaman;
        if(tower)
        {
            var roof=sim.PlaceSettlementPlan(Tribe.Blue,4,18,20);
            roof.Construction.Wood=roof.Construction.RequiredWood;
            roof.Construction.Stage=4;
            Check(sim.OrderEnterDwelling(shaman,roof),"assign tower");
            for(int i=0;!shaman.InGuardTower && i<160;i++) sim.Tick();
            Check(shaman.InGuardTower,"tower occupied");
        }
        else
        {
            var balloon=sim.LaunchVehicle(Tribe.Blue,3,18,20);
            Check(sim.OrderBoard(shaman,balloon),"board balloon");
            for(int i=0;shaman.Boat==null && i<160;i++) sim.Tick();
            Check(shaman.Boat==balloon && sim.OrderBoatMove(balloon,45,26),"start balloon voyage");
            for(int i=0;i<12;i++) sim.Tick();
        }

        LandBridgeFlight flight=null;
        LightningStrike lightning=null;
        sim.LightningStarted+=s=>{lightning=s;flight=s.Flight;};
        sim.SwarmStarted+=s=>flight=s.Flight;
        sim.HypnotismStarted+=s=>flight=s.Flight;
        sim.EnchantmentStarted+=s=>flight=s.Flight;
        sim.HazardStarted+=s=>flight=s.Flight;
        sim.SummonStarted+=s=>flight=s.Flight;
        sim.ExceptionalStarted+=s=>flight=s.Flight;
        sim.FireDisasterStarted+=s=>flight=s.Flight;
        sim.GroundSpellStarted+=s=>flight=s.Flight;
        sim.FlattenStarted+=s=>flight=s.Flight;
        sim.ConvertStarted+=s=>flight=s.Flight;
        sim.Orders.SetSpellCharging(model,false);
        sim.GrantHeadShot(model);
        float startX=shaman.X,startZ=shaman.Z,targetX=startX+2,targetZ=startZ+3;
        int start=sim.TickNumber,stock=sim.SpellShots(model);
        if(model==12)
        {
            int firstY=-1,lastY=-1;
            sim.BridgeProjectile+=(px,pz,h)=>{if(firstY<0) firstY=h;lastY=h;};
            Check(sim.Orders.CastSpell(12,targetX,targetZ),"Land Bridge from tower");
            for(int n=0;n<sim.WindupTicks;n++) sim.Tick();
            Check(firstY==832 && Math.Abs(lastY-256)<108 && sim.SpellShots(12)==stock-1,
                $"Land Bridge tower origin, aimed altitude and debit: {firstY}, {lastY}, {sim.SpellShots(12)}");
            return;
        }
        Check(sim.Orders.CastSpell(model,targetX,targetZ) && flight!=null,"ordinary rune "+model);
        for(int i=0;i<5;i++) sim.Tick();
        var launch=flight.LaunchPoint;
        int height=TerrainSurface.CasterAltitude(field,shaman)+shaman.TowerDeckHeight+96;
        Check(launch.x==shaman.X && launch.z==shaman.Z && launch.altitude==height,
            $"rune {model}, tower {tower}, projected {launch} from observed {(shaman.X,shaman.Z,height)}");
        Check(tower || startX!=shaman.X || startZ!=shaman.Z,"balloon moved during gesture");
        if(lightning!=null)
        {
            var offset=LandBridgeFlight.OffsetInDirection((int)Math.Round((shaman.X-lightning.TargetX)*512),
                (int)Math.Round((shaman.Z-lightning.TargetZ)*512),1536);
            Check(lightning.CloudX==lightning.TargetX+offset.x/512f && lightning.CloudZ==lightning.TargetZ+offset.z/512f,
                "cloud aligned to release bearing");
        }
        int arrival=start+flight.ReleaseTurn;
        while(sim.TickNumber<arrival-1) sim.Tick();
        Check(sim.SpellShots(model)==stock,"shot remains available until arrival");
        sim.Tick();
        Check(sim.SpellShots(model)==stock-1,"only one charge collected at arrival for "+model);
        Check(flight.LaunchPoint==launch,"projectile stays at its launch origin after the cast");
    }
}
