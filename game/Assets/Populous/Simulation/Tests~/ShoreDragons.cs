using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Dragons()
    {
        SummonChecks.CheckAngelHunt();
        Console.WriteLine("A restored mid-lift replay matched through the flame, throw, landing and death.");
        static SummonedAngel Call(IslandSimulation sim,float x,float z,Tribe colour)
        {
            sim.SetViewer(colour);
            sim.GrantHeadShot(13);
            Check(sim.Orders.CastSpell(13,x,z),$"sky summon {colour} @ {sim.Leader.X},{sim.Leader.Z} to {x},{z} status {sim.CheckPlayerSpellTarget(13,x,z)} count {sim.SpellShots(13)}");
            for(int t=0;t<80 && sim.Angels.All(a=>a.Tribe!=colour);t++)sim.Tick();
            return sim.Angels.Single(a=>a.Tribe==colour);
        }

        var (game,_)=World(new ShoreRules(Roster(2,2)));
        for(int n=0;n<95;n++)game.Tick();
        var red=game.LeaderOf(Tribe.Dakini);
        var start=ShoreMap.Classic.Camp(0,0,4);
        var one=Call(game,start.x,start.z,Tribe.Blue);
        var two=Call(game,red.X,red.Z,Tribe.Dakini);
        int blows=0;
        for(int i=0;i<850 && one.Alive && two.Alive;i++)
        {
            game.Tick();
            if(one.BiteTurn==game.TickNumber || two.BiteTurn==game.TickNumber)blows++;
        }
        Check(one.Alive!=two.Alive && blows>4 && one.Life<10000 && two.Life<10000,"hostile dragon duel "+blows);
        Console.WriteLine($"Aerial duel, {blows} exchanges, {one.Life} / {two.Life} health after {game.TickNumber} turns.");

        (game,_)=World(new ShoreRules(Roster(2,2)));
        for(int n=0;n<95;n++)game.Tick();
        red=game.LeaderOf(Tribe.Dakini);
        (red.X,red.Z)=(start.x+3,start.z+3);
        one=Call(game,start.x,start.z,Tribe.Blue);
        game.SetViewer(Tribe.Dakini);
        int sent=0;
        game.Orders.Submit=order=>
        {
            Check(!game.Orders.Resolve(Tribe.Blue,order),"ally accepted dragon strike packet");
            if(!game.Orders.Resolve(Tribe.Dakini,order))return false;
            sent++;
            return true;
        };
        for(int bolt=0;bolt<4;bolt++)
        {
            for(int t=0;t<30 && game.IsShamanCasting;t++)game.Tick();
            game.GrantHeadShot(3);
            Check(game.Orders.OrderSkyBolt(one,true) && sent==bolt+1,"target flying dragon "+bolt);
            for(int t=0;t<32 && one.Life==10000-bolt*2500;t++)game.Tick();
            Check(one.Life==7500-bolt*2500 && one.Alive==(bolt<3),"each bolt hits just once, "+bolt+" life "+one.Life);
        }
        Check(!game.Orders.OrderSkyBolt(one,true),"already fallen target");
        Console.WriteLine("Four aimed bolts each took exactly one quarter of the moving dragon's health.");

        // A prepared defending tribe uses its actual garrison and mana.
        (game,_)=World(new ShoreRules(Roster(2),training:true));
        game.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        for(int n=0;n<40;n++)game.Tick();
        Check(game.SpendSpellShot(13),"reserve the sky for a single attacker");
        int charges=game.SpellShots(3);
        one=Call(game,game.LeaderOf(Tribe.Dakini).X,game.LeaderOf(Tribe.Dakini).Z,Tribe.Dakini);
        game.SetViewer(Tribe.Blue);
        Check(game.SetSteward(Tribe.Blue,ShorePlayer.Hard),"hand over to a defender");
        // The AI must decide in the simulated turn, never ask the
        // current viewer to send a second, client-dependent order.
        game.Orders.Submit=order=>throw new InvalidOperationException($"AI submitted {order.Kind} as a human");
        bool locked=false;
        for(int n=0;n<900 && one.Alive;n++)
        {
            game.Tick();
            if(game.MyPeople.Any(p=>p.SkyTarget==one))locked=true;
        }
        int bolts=charges-game.SpellShots(3);
        Console.WriteLine($"Defence used {bolts} bolts, focus fire {locked}, dragon health {one.Life}, kills {one.Kills} at turn {game.TickNumber}.");
        Check(locked && !one.Alive && bolts>0,"defenders ignored a dragon over their own settlement");

        var land=new Program.Field(64);
        for(int z=0;z<64;z++)for(int x=0;x<64;x++)land.SetHeight(x,z,256);
        var squad=Enumerable.Range(0,7).Select(i=>(Tribe.Dakini,UnitRole.Firewarrior,25+i%2,19+i%4)).
            Append((Tribe.Dakini,UnitRole.Brave,22,21)).ToArray();
        game=IslandSimulation.CreateFourTribeMatch(land,17,20,new[]{(13f,20f)},squad,4403);
        game.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        game.GrantHeadShot(13);
        Check(game.Orders.CastSpell(13,22,20),"defence summon");
        for(int t=0;t<120 && game.Angels.Count<1;t++)game.Tick();
        one=game.Angels.Single();
        bool retaliated=false;
        for(int t=0;t<130 && one.Alive;t++)
        {
            game.Tick();
            if(one.Target?.Role==UnitRole.Firewarrior && one.GunnerTurn>0)retaliated=true;
        }
        Check(retaliated && !one.Alive && !one.Departing,"did not die to concentrated fire, "+one.Life);
        Console.WriteLine($"Seven Firewarriors brought it down in {one.DiedAt-one.Born} turns. It targeted a shooter over a closer Brave.");

        // Unopposed, it finishes the last throw and leaves the remaining
        // villagers alive. Leaving the map is distinct from being shot down.
        var crowd=Enumerable.Range(0,14).Select(i=>(Tribe.Dakini,UnitRole.Brave,22+i%3,21+i/3)).ToArray();
        game=IslandSimulation.CreateFourTribeMatch(land,17,20,new[]{(13f,20f)},crowd,4403);
        game.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        game.GrantHeadShot(13);
        Check(game.Orders.CastSpell(13,22,20),"unopposed summon");
        for(int t=0;t<120 && game.Angels.Count<1;t++)game.Tick();
        one=game.Angels.Single();
        for(int t=0;t<1250 && game.Angels.Count>0;t++)game.Tick();
        Check(one.Departing && one.Kills==8 && game.Angels.Count==0 && game.Enemies.Count(p=>p.IsAlive)==6 &&
            game.Enemies.All(p=>p.AngelCarrier==null),"hunt failed to end after eight throws, kills "+one.Kills);
        Console.WriteLine("A full hunt ended after eight captures. Six villagers survived.");

        (game,_)=World(new ShoreRules(Roster(2),training:true));
        game.SetSteward(Tribe.Dakini,ShorePlayer.Human);
        var house=game.Dwellings.First(d=>d.IsHouse && d.Tribe==Tribe.Dakini);
        var home=ShoreMap.Classic.Camp(0);
        for(int i=0;i<30;i++)game.Tick();
        var guest=house.Occupants.First(p=>p.IsInsideHut);
        foreach(var p in game.Enemies.Where(p=>p!=guest))
        {
            p.X=home.x;p.Z=home.z;
            p.IsInvisible=true;
        }
        game.Shaman.IsInvisible=true;
        game.Shaman.X=house.X+5;game.Shaman.Z=house.Z;
        one=Call(game,house.X,house.Z,Tribe.Blue);
        for(int i=0;i<200 && one.CapturedAt<0;i++)game.Tick();
        Check(one.Target==guest && one.Hunt.RoofPickup && guest.AngelCarrier==one && !guest.IsInsideHut &&
            !house.Occupants.Contains(guest),$"failed to extract a resident. Target {one.Target?.Role} #{one.Target==guest} life {one.Life} phase {one.Hunt.Current} roof {one.Hunt.RoofPickup} guest {guest.IsInsideHut} at {guest.X}/{guest.Z}, hp {guest.Life}, alarm {guest.HouseAlarmTurn} guest inside seat {house.Occupants.Contains(guest)}");
        Console.WriteLine("The dragon pulled a resident from an occupied house and vacated their seat.");

        // Resolve the final shot via the same seat/id packet as a remote player.
        var gunner=game.Enemies.First(p=>p.Role==UnitRole.Firewarrior && !p.IsInsideHut);
        (gunner.X,gunner.Z)=(one.X+2,one.Z);
        one.Life=500;
        gunner.NextFireTurn=game.TickNumber;
        game.SetViewer(Tribe.Dakini);
        int accepted=0;
        game.Orders.Submit=order=>
        {
            Check(!game.Orders.Resolve(Tribe.Blue,order),"unauthorised focus order");
            if (!game.Orders.Resolve(Tribe.Dakini,order))return false;
            accepted++;
            return true;
        };
        Check(game.Orders.OrderFocusDragon(gunner,one) && accepted==1 && gunner.SkyTarget==one,"focus order");
        for(int i=0;i<25;i++)game.Tick();
        Check(!one.Alive && guest.IsAlive && !guest.IsAirborne && guest.AngelCarrier==null && guest.ScorchedAt<0 &&
            gunner.SkyTarget==null,"killing the dragon early should drop a living captive safely from low altitude");
        Console.WriteLine("A guest's focused volley killed the wounded carrier early. The resident survived the fall.");
    }
}
