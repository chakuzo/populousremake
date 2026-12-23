using System;
using System.Linq;
using PopulousRemake;

internal static class CoastalVolleyChecks
{
    internal static void Run()
    {
        foreach (int model in new[]{1,3})
        {
            CoastalTower(model,0);
            CoastalTower(model,model==1 ? 5 : 2);
            CoastalTower(model,1,shaman:true,move:true);
            CoastalTower(model,1,ridge:true);
            FootWatch(model,0,128,2,true,false);
            FootWatch(model,1,127,2,true,false);
            FootWatch(model,2,128,2,true,true);
            FootWatch(model,1,640,3,true,true);
            FootWatch(model,1,127,4,false,true);
        }
        foreach(var role in new[]{UnitRole.Brave,UnitRole.Warrior,UnitRole.Preacher,UnitRole.Spy,UnitRole.Firewarrior,UnitRole.Shaman})
            LethalVolley(0,role,false);
        LethalVolley(1,UnitRole.Warrior,false);
        LethalVolley(3,UnitRole.Shaman,false);
        LethalVolley(1,UnitRole.Brave,true);
        LethalVolley(3,UnitRole.Spy,true);
        foreach(var (grade,speed) in new[]{(-256,128),(-128,96),(-48,76),(0,68),(48,52),(128,32),(256,3)})
            VolleySlope(grade,speed);
        foreach(bool fatal in new[]{false,true})
            foreach(var pace in new[]{0,96,180,-76}) VolleyCarry(fatal,pace);
        Bystander(55,Tribe.Dakini,100);
        Bystander(56,Tribe.Dakini,0);
        Bystander(-456,Tribe.Dakini,100);
        Bystander(-457,Tribe.Dakini,0);
        Bystander(55,Tribe.Matak,0);
        Bystander(55,Tribe.Dakini,100,shieldTarget:true);
        Bystander(55,Tribe.Dakini,0,shieldBystander:true);
    }

    private static void FootWatch(int model,int count,int height,int distance,bool march,bool expect)
    {
        var field=Field(true);
        var sim=IslandSimulation.CreateFourTribeMatch(field,5,5,new[]{(5f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Firewarrior,48,24),(Tribe.Chumara,UnitRole.Spy,33,23),(Tribe.Chumara,UnitRole.Brave,33,25)},4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var gunner=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
        var riders=sim.Enemies.Where(p=>p.Tribe==Tribe.Chumara).Take(count).ToArray();
        var ship=sim.LaunchVehicle(Tribe.Chumara,model,31,25);
        foreach(var other in sim.Enemies.Where(p=>!riders.Contains(p))) {other.X=5;other.Z=44;}
        foreach(var p in riders)
        {
            p.SetLife(1400);
            if(!sim.OrderBoard(p,ship))throw new InvalidOperationException($"Shore crew boarding {model}/{count}/{height}/{distance}");
        }
        for(int t=0;t<160 && ship.Passengers.Count<count;t++)sim.Tick();
        if(ship.Passengers.Count!=count)throw new InvalidOperationException("Shore crew not seated");
        for(int z=0;z<field.Size;z++) for(int x=33;x<field.Size;x++) field.SetHeight(x,z,x>=31+distance ? height : 16);
        gunner.X=31+distance;gunner.Z=25;
        if(march && !sim.Orders.OrderGroundMove(gunner,31+distance,38))throw new InvalidOperationException("Bank walk");
        int fired=-1;SimUnit victim=null;
        sim.FirewarriorHit+=p=>victim=p;
        for(int i=0;i<12 && victim==null;i++)
        {
            sim.Tick();
            if (gunner.FirewarriorReleaseTurn!=sim.TickNumber) continue;
            if(march && !gunner.HasDestination)throw new InvalidOperationException("Foot gunner abandoned bank order");
            if(sim.FirewarriorShots.Count(b=>b.Shooter==gunner && riders.Contains(b.Target))!=2)
                throw new InvalidOperationException("Foot gunner missed the occupied ship");
            fired=sim.TickNumber;
        }
        if(!expect)
        {
            if(fired>=0 || victim!=null)throw new InvalidOperationException("Foot gunner fired at empty or distant hull");
            return;
        }
        if(fired<0 || !riders.Contains(victim) || victim.MaxLife-victim.Life!=200 ||
            riders.Any(p=>p!=victim && p.MaxLife-p.Life!=100) || ship.Life!=4900 || ship.Passengers.Count!=count)
            throw new InvalidOperationException($"Foot gunner {model}/{count} at {height}, distance {distance}, march {march}, release {fired}, " +
                $"victim {victim?.Role}, losses {string.Join(",",riders.Select(p=>p.MaxLife-p.Life))}, hull {ship.Life}/{ship.Passengers.Count}");
    }

    private static Program.Field Field(bool coast)
    {
        var field=new Program.Field(64){CellNavigation=true};
        for(int z=0;z<64;z++)for(int x=0;x<64;x++)
            field.SetHeight(x,z,coast && x>=22 && x<=32 ? 0 : 256);
        return field;
    }

    private static void CoastalTower(int model,int count,bool shaman=false,bool move=false,bool ridge=false)
    {
        var crew=Enumerable.Range(0,5).Select(i=>(33f,23f+i)).ToArray();
        // Preserve the west-facing coast from the measured boat launches: six cells
        // separate the deck and hull, with the last two vertex columns at sea level.
        var field=Field(true);
        if (ridge) for(int j=0;j<field.Size;j++) field.SetHeight(35,j,512);
        var sim=IslandSimulation.CreateFourTribeMatch(field,33,25,crew,
            new[]{(Tribe.Dakini,UnitRole.Firewarrior,10,15)},4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        var guard=sim.Enemies[0];
        var ship=sim.LaunchVehicle(Tribe.Blue,model,31,25);
        // The measured bow pointed east. The first occupied seat was (-128,+40)
        // from the hull centre; the heading matters at this cliff edge.
        ship.FacingX=1; ship.FacingZ=0;
        var riders=shaman ? new[]{sim.Shaman} : sim.Braves.Take(count).ToArray();
        foreach(var person in riders)
        {
            person.SetLife(shaman ? 1701 : 1400);
            if (!sim.OrderBoard(person,ship)) throw new InvalidOperationException("Boarding the coastal volley fixture failed.");
        }
        while(ship.Passengers.Count<count && sim.TickNumber<160)sim.Tick();
        if (ship.Passengers.Count!=count) throw new InvalidOperationException("The coastal crew did not embark.");
        foreach(var idle in sim.Braves.Prepend(sim.Shaman).Where(p=>p.Boat==null)) {idle.X=5;idle.Z=5;}
        // Hostility began at turn 110 in the original, after the balloon settled.
        while (sim.TickNumber<110) sim.Tick();
        var tower=sim.PlaceSettlementPlan(Tribe.Dakini,4,37,25);
        tower.Construction.Wood=tower.Construction.RequiredWood;
        tower.Construction.Stage=4;
        guard.X=37;guard.Z=23;
        if (!sim.OrderEnterDwelling(guard,tower)) throw new InvalidOperationException("No garrison in the coastal volley fixture.");
        int hit=-1,expectedHull=4900;
        sim.FirewarriorHit+=p=>
        {
            if (hit>=0 || p.Boat!=ship) return;
            hit=sim.TickNumber;
            bool inHullCell=GridRoutes.Nearest(p.X,64)==GridRoutes.Nearest(ship.X,64) &&
                GridRoutes.Nearest(p.Z,64)==GridRoutes.Nearest(ship.Z,64);
            expectedHull=inHullCell ? 4900 : 5000;
        };
        bool sailing=false;
        int end=sim.TickNumber+100;
        while(sim.TickNumber<end && hit<0)
        {
            sim.Tick();
            if (move && !sailing && guard.FirewarriorReleaseTurn==sim.TickNumber)
                sailing=sim.OrderBoatMove(ship,27,28);
        }
        if (count==0 || ridge)
        {
            if (hit>=0 || guard.FirewarriorReleaseTurn>=0) throw new InvalidOperationException($"Vessel {model}, crew {count}, ridge {ridge}, hit {hit}, last volley {guard.FirewarriorReleaseTurn}, deck {guard.InGuardTower}, hull {ship.X},{ship.Z}.");
            return;
        }
        if (hit<0 || !guard.InGuardTower || ship.Life!=expectedHull || ship.Passengers.Count!=count)
            throw new InvalidOperationException($"Vessel {model}: hit {hit}, garrison {guard.InGuardTower}, hull {ship.Life}, crew {ship.Passengers.Count}/{count}, sailing {sailing}, hull at ({ship.X},{ship.Z}), first rider at ({riders[0].X},{riders[0].Z}).");
        if (move && (!sailing || Math.Abs(ship.X-31)+Math.Abs(ship.Z-25)<.1f))
            throw new InvalidOperationException("The craft had not moved when the volley hit.");
        var losses=riders.Select(p=>p.MaxLife-p.Life).OrderBy(v=>v).ToArray();
        if (losses[^1]!=(shaman ? 950 : 500) || losses.Take(count-1).Any(loss=>loss!=100))
            throw new InvalidOperationException("Unexpected damage to the crew of vessel "+model+": "+string.Join(",",losses));
        sim.Tick();
        if(ship.Life!=5000)throw new InvalidOperationException("The occupied vessel failed to recover its normal hull life.");
    }

    private static void VolleyCarry(bool fatal,int pace)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Field(false),48,48,new[]{(48f,49f)},
            new[]{(Tribe.Matak,UnitRole.Firewarrior,22,25),(Tribe.Dakini,UnitRole.Brave,25,25)},4752);
        var shooter=sim.Enemies[0];
        var victim=sim.Enemies[1];
        victim.SetLife(fatal ? 80 : 1400);
        if (!sim.OrderTribalAttack(shooter,victim)) throw new InvalidOperationException("No carry shot");
        for(int n=0;n<14 && !victim.IsAirborne;n++)
        {
            victim.X=25;victim.Z=25;
            victim.GroundVelocityX=pace;
            victim.GroundVelocityZ=-47;
            sim.Tick();
        }
        if (!victim.IsAirborne || victim.IsAlive==fatal) throw new InvalidOperationException("Missing volley carry hit");
        float x=victim.X,z=victim.Z;
        sim.Tick();
        int vx=pace+68;
        int dx=(int)Math.Round(512*(victim.X-x)),dz=(int)Math.Round(512*(victim.Z-z));
        if(dx!=2*vx-2*Math.Sign(vx) || dz!=-92)
            throw new InvalidOperationException($"Volley carry {pace} / {fatal} moved {dx},{dz}");
    }

    private static void VolleySlope(int grade,int expectedSpeed)
    {
        var field=Field(false);
        var sim=IslandSimulation.CreateFourTribeMatch(field,48,48,new[]{(48f,49f)},
            new[]{(Tribe.Blue,UnitRole.Firewarrior,22,25),(Tribe.Dakini,UnitRole.Preacher,25,25)},4752);
        var shooter=sim.Enemies[0];
        var victim=sim.Enemies[1];
        victim.Life=80;
        if (!sim.OrderTribalAttack(shooter,victim)) throw new InvalidOperationException("No shot in slope control");
        sim.Tick();
        for (int z=21;z<=29;z++) for(int x=23;x<=27;x++) field.SetHeight(x,z,768+(x-25)*grade);
        for (int i=0;i<15 && victim.IsAlive;i++)
        {
            victim.X=25;victim.Z=25;
            victim.GroundVelocityX=victim.GroundVelocityZ=0;
            sim.Tick();
        }
        if(victim.IsAlive)throw new InvalidOperationException("Shot missed the slope control");
        float x0=victim.X;
        sim.Tick();
        int dx=(int)Math.Round(512*(victim.X-x0));
        if (dx!=2*expectedSpeed-2)
            throw new InvalidOperationException($"Firewarrior shot on grade {grade} moved {dx} raw units, expected {2*expectedSpeed-2}");
    }

    private static void LethalVolley(int model,UnitRole role,bool fatalBystander)
    {
        var field=Field(model!=0);
        var sim=IslandSimulation.CreateFourTribeMatch(field,8,8,new[]{(8f,9f)},
            new[]{(Tribe.Matak,UnitRole.Firewarrior,48,25),(Tribe.Dakini,role,33,25),(Tribe.Dakini,UnitRole.Brave,33,24)},4752);
        var shooter=sim.Enemies[0];
        var target=sim.Enemies[1];
        var other=sim.Enemies[2];
        SimBoat ship=null;
        if (model!=0)
        {
            ship=sim.LaunchVehicle(Tribe.Dakini,model,31,25);
            foreach(var rider in new[]{target,other})
                if (!sim.OrderBoard(rider,ship)) throw new InvalidOperationException("Casualty crew could not board");
            for(int i=0;i<180 && ship.Passengers.Count<2;i++)sim.Tick();
            if(ship.Passengers.Count!=2) throw new InvalidOperationException("Casualty crew never reached the vessel");
        }
        else
        {
            target.X=25; target.Z=25;
            other.X=45; other.Z=45;
        }
        shooter.X=model==0 ? 22 : 33; shooter.Z=25;
        var casualty=fatalBystander ? other : target;
        casualty.Life=80;
        var survivor=fatalBystander ? target : other;
        survivor.SetLife(1900);
        if (!sim.OrderTribalAttack(shooter,target))throw new InvalidOperationException("No ordered volley on casualty");
        for(int i=0;i<20 && casualty.IsAlive;i++)sim.Tick();
        int turn=sim.TickNumber,fallingDraw=casualty.Role==UnitRole.Shaman ? 488 : 152;
        int impactDraw=model!=0 ? fallingDraw : casualty.Role==UnitRole.Shaman ? 584 : 296;
        if (casualty.IsAlive || casualty.AirDraw!=impactDraw || casualty.Boat!=null || !casualty.IsAirborne ||
            ship!=null && (ship.Passengers.Count!=1 || survivor.Boat!=ship))
            throw new InvalidOperationException($"Lethal volley on {role} at {model} did not release the casualty normally");
        float x=casualty.X,z=casualty.Z;
        int start=TerrainSurface.SpellAltitude(field,x,z)+(int)casualty.AirHeight;
        int[] rise=model!=0 ? new[]{276,350,392,402} : new[]{156,170,152,102};
        foreach(int expected in rise)
        {
            sim.Tick();
            int actual=TerrainSurface.SpellAltitude(field,casualty.X,casualty.Z)+(int)casualty.AirHeight;
            if (actual!=start+expected || !casualty.IsDying || casualty.SpiritDraw(sim.TickNumber)>=0)
                throw new InvalidOperationException($"Lethal volley on {role} at {model}, height {actual-start}/{expected} or early departure");
        }
        if (Math.Abs(casualty.X-x)+Math.Abs(casualty.Z-z)<.2f)
            throw new InvalidOperationException("Volley casualty did not travel from the point of impact");
        for(int i=0;i<40 && casualty.SpiritDraw(sim.TickNumber)<0;i++) sim.Tick();
        bool sea=TerrainSurface.SpellAltitude(field,casualty.X,casualty.Z)<=field.WaterHeight;
        bool shaman=casualty.Role==UnitRole.Shaman;
        int soulDraw=sea ? (shaman ? 360 : 320) : (shaman ? 680 : 304);
        if (casualty.IsAirborne || casualty.WaterSoul!=sea || casualty.SpiritDraw(sim.TickNumber)!=soulDraw ||
            casualty.SoulStart<turn+8 || !survivor.IsAlive || sea && casualty.SpiritHeight(sim.TickNumber,0)!=40)
            throw new InvalidOperationException($"Volley casualty {role} at {model} did not settle before its soul");
    }

    private static void Bystander(int rawOffset,Tribe owner,int expected,bool shieldTarget=false,bool shieldBystander=false)
    {
        const float targetX=25+200f/512;
        var sim=IslandSimulation.CreateFourTribeMatch(Field(false),48,48,new[]{(48f,49f)},
            new[]{(Tribe.Matak,UnitRole.Firewarrior,21,25),(Tribe.Dakini,UnitRole.Brave,25,25),(owner,UnitRole.Brave,42,42)},4752);
        var shooter=sim.Enemies[0];var victim=sim.Enemies[1];var other=sim.Enemies[2];
        victim.X=targetX;
        if (shieldTarget) { victim.IsShielded=true;victim.ShieldEnds=100; }
        if (shieldBystander) { other.IsShielded=true;other.ShieldEnds=100; }
        if (!sim.OrderTribalAttack(shooter,victim)) throw new InvalidOperationException("No initial volley for the bystander test.");
        sim.Tick();
        other.X=targetX+rawOffset/512f;other.Z=25;other.SetLife(1400);
        int health=victim.Life;
        bool impact=false;
        sim.FirewarriorHit+=p=>impact|=p==victim;
        for(int i=0;i<10 && !impact;i++)
        {
            victim.X=targetX;victim.Z=25;
            other.X=targetX+rawOffset/512f;other.Z=25;
            sim.Tick();
        }
        if(!impact || (victim.Life==health)!=shieldTarget || 1400-other.Life!=expected ||
            (shieldTarget && !victim.IsAirborne) || (shieldBystander && !other.IsAirborne))
            throw new InvalidOperationException($"Volley cell offset {rawOffset} for {owner}, lost {1400-other.Life}, expected {expected}.");
    }
}
