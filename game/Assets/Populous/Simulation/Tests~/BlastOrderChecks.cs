using System;
using PopulousRemake;

internal static class BlastOrderChecks
{
    internal static void Run()
    {
        foreach (string job in new[]{"march","queue","attack","roof","house","post","replace","hostile","fatal","tower","school","balloon","prayer","timber","build","escort"})
            CheckOrder(job);
        CatchInBalloon();
        Console.WriteLine("Surviving people kept or replaced their ground orders across a Shaman's Blast.");
    }

    private static void CatchInBalloon()
    {
        var field=new Program.Field(64);
        for(int z=0;z<64;z++)
        for(int x=0;x<64;x++)field.SetHeight(x,z,800);
        var sim=IslandSimulation.CreateFourTribeMatch(field,18,13,new[]{(6f,40f)},
            new[]{(Tribe.Dakini,UnitRole.Warrior,16,16),(Tribe.Matak,UnitRole.Brave,44,47)},4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var passenger=sim.Enemies[0];
        passenger.SetLife(3200);
        var hull=sim.LaunchVehicle(Tribe.Dakini,3,25,16);
        if (!sim.OrderBoard(passenger,hull)) throw new Exception("Balloon pickup refused.");
        for(int i=0;i<32;i++)sim.Tick();
        if (sim.SpellShots(2)==0)sim.GrantHeadShot(2);
        if (!sim.Orders.CastSpell(2,passenger.X+.95f,passenger.Z)) throw new Exception("Blast on boarder refused.");
        bool caught=false;
        for(int i=0;i<80 && passenger.Boat==null;i++)
        {
            bool above=passenger.IsAirborne && passenger.AirHeight>0;
            sim.Tick();
            caught=above && passenger.Boat==hull;
        }
        if (!caught) throw new Exception("A nearby balloon lost the airborne passenger.");
        for(int i=0;i<8;i++)
        {
            sim.Tick();
            if (passenger.IsAirborne || passenger.GroundShoved || passenger.Boat!=hull ||
                Math.Abs(passenger.X-hull.X)>.51f || Math.Abs(passenger.Z-hull.Z)>.51f)
                throw new Exception("Boarded passenger continued their independent Blast trajectory.");
        }
    }

    private static void CheckOrder(string job)
    {
        var field=new Program.Field(64);
        for(int z=0;z<field.Size;z++)
        for(int x=0;x<field.Size;x++) field.SetHeight(x,z,512);
        bool hostile=job=="hostile" || job=="fatal";
        var sim=IslandSimulation.CreateFourTribeMatch(field,16,13,new[]{(16f,16f)},
            new[]{(Tribe.Dakini,UnitRole.Warrior,hostile ? 16 : 32,16),
                (Tribe.Matak,UnitRole.Brave,45,40)},4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var person=hostile ? sim.Enemies[0] : sim.Brave;
        var victim=hostile ? sim.Brave : sim.Enemies[0];
        if (hostile) { victim.X=32; victim.Z=16; }
        person.SetLife(job=="fatal" ? 25 : 3200);
        victim.SetLife(3200);
        DwellingSite site=null;
        SimBoat hull=null;
        if(job=="balloon") hull=sim.LaunchVehicle(Tribe.Blue,3,30,20);
        if(job=="prayer") sim.StartFirestormHead(29,19,1000,3,6,768);
        if(job=="timber" || job=="build") sim.StartDwellings(new[]{(28,19,500)});
        if(job=="build")site=sim.PlaceSettlementPlan(Tribe.Blue,1,32,21);
        if(job is "house" or "post" or "roof" or "tower" or "school")
        {
            site=sim.PlaceSettlementPlan(job=="roof" ? Tribe.Dakini : Tribe.Blue,job=="post" ? 17 : job=="tower" ? 4 : job=="school" ? 8 : 1,32,21);
            Need(site!=null,"placed the structure");
            if (job!="post")
            {
                var hut=site.Construction;
                hut.Wood=hut.RequiredWood;hut.Stage=4;
                field.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,site.Model);
                sim.Tick();
            }
            if (job=="roof") {
                // Move the rival spectator clear of the building entrance.
                victim.X=43; victim.Z=40;
            }
        }
        bool issued=job switch {
            "attack"=>sim.Orders.OrderAttack(person,victim),
            "hostile" or "fatal"=>sim.OrderTribalAttack(person,victim),
            "roof"=>sim.Orders.OrderBuildingAttack(person,site.Walls),
            "house" or "post" or "tower" or "school"=>sim.Orders.OrderEnterDwelling(person,site),
            "balloon"=>sim.Orders.OrderBoard(person,hull),
            "prayer"=>sim.Orders.OrderWorship(person,WorshipSite.Firestorm),
            "timber"=>sim.Orders.OrderGatherWood(person,sim.WoodSources[0]),
            "build"=>sim.Orders.OrderBuild(person,site),
            "escort"=>sim.Orders.OrderGuardShaman(person,sim.Shaman),
            "queue"=>sim.Orders.IssueCommandList(person,new[]{new FollowerCommand(FollowerAction.Walk,28,18),
                new FollowerCommand(FollowerAction.Walk,28,23),new FollowerCommand(FollowerAction.Walk,18,23)}),
            _=>sim.Orders.OrderGroundMove(person,32,20)
        };
        Need(issued,"issued the order");
        if (sim.SpellShots(2)==0)sim.GrantHeadShot(2);
        Need(sim.Orders.CastSpell(2,18,16),"cast on advancing follower");
        bool flight=false,settled=false,done=false,passingFirst=false,passingSecond=false;
        for(int i=0;i<440 && !done;i++)
        {
            sim.Tick();
            bool moving=person.IsAirborne || person.GroundShoved;
            if (!flight && person.IsAirborne)
            {
                flight=true;
                if (job=="replace") Need(sim.Orders.OrderGroundMove(person,23,8),"replaced walk in the air");
            }
            if (!flight) continue;
            if (job=="queue" && person.CommandList is {} list)
            {
                passingFirst |= list.Index==1;
                passingSecond |= list.Index==2;
            }
            if (job=="fatal") { done=!person.IsAlive && !person.HasAttackOrder && !person.HasDestination; continue; }
            if (moving && !settled)
            {
                if(job=="attack" || job=="hostile")
                    Need(person.AttackTarget==victim && person.HasAttackOrder,"opponent lost during flight");
                if(job=="roof")Need(person.BuildingTarget==site.Walls && !person.HittingBuilding,"wall order lost or hit in flight");
                if(job=="house")Need(person.Residence==site && !person.Sheltered,"entered or lost the house while airborne");
                if(job=="school") Need(person.HutOrder==site.Construction && site.Construction.Trainee!=person,"lost school place or trained in air");
                if(job=="balloon") Need(person.BoardingBoat==hull || person.Boat==hull,"lost pickup");
                if(job=="prayer") Need(sim.HasWorshipOrder(person) && !sim.FirestormHead.IsPraying(person),"lost prayer or prayed in the air");
                if(job=="timber") Need(person.ManualTimber && person.Source==sim.WoodSources[0],"lost reserved tree");
                if(job=="build") Need(person.HutOrder==site.Construction,"lost building work");
                if(job=="escort") Need(person.GuardedShaman==sim.Shaman,"lost escort");
                if(job=="post")Need(person.GuardStation==site,"abandoned guard post");
                continue;
            }
            if (moving) continue;
            settled=true;
            bool Near(float x,float z) => Math.Abs(person.X-x)<1 && Math.Abs(person.Z-z)<1;
            done=job switch {
                "attack" or "hostile"=>person.InCombat && person.AttackTarget==victim,
                "roof"=>person.HittingBuilding && site.Walls.Damage>0,
                "house" or "tower"=>person.Sheltered && person.Residence==site,
                "school"=>site.Construction.Trainee==person,
                "balloon"=>person.Boat==hull && !person.IsAirborne && !person.GroundShoved,
                "prayer"=>sim.FirestormHead.IsPraying(person),
                "timber"=>person.WoodCarrying==100,
                "build"=>person.HutOrder==site.Construction && (person.WoodCarrying>0 || site.Construction.Wood>0),
                "escort"=>person.GuardedShaman==sim.Shaman && Near(sim.Shaman.X,sim.Shaman.Z),
                "post"=>Near(site.X,site.Z) && person.GuardStation==site,
                "queue"=>person.CommandList==null && Near(18,23) && passingFirst && passingSecond,
                "replace"=>Near(23,8) && !person.HasDestination,
                _=>Near(32,20) && !person.HasDestination
            };
        }
        Need(flight && done,"completed after landing, at "+person.X+","+person.Z+", goal "+person.GoalX+","+person.GoalZ+", remaining "+person.HasDestination);
        void Need(bool value,string step)
        {
            if (!value) throw new InvalidOperationException("Blast order "+job+" "+step+" on turn "+sim.TickNumber);
        }
    }
}
