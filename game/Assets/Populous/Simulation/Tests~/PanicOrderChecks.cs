using System;
using System.Reflection;
using PopulousRemake;

internal static class PanicOrderChecks
{
    internal static void Run()
    {
        foreach(int spell in new[]{5,8})
        foreach(string order in new[]{"walk","replace","queue","attack","roof","redirect-attack","redirect-roof","redirect-house","redirect-tower"})
            Exercise(spell,order);
        Console.WriteLine("Fleeing followers kept their ordinary assignments and followed replacement ground, combat and doorway orders after Swarm and Firestorm.");
    }

    private static void Exercise(int spell,string order)
    {
        var field=new Program.Field(64);
        for(int z=0;z<64;z++)
        for(int x=0;x<64;x++)field.SetHeight(x,z,512);
        var sim=IslandSimulation.CreateFourTribeMatch(field,16,13,new[]{(16f,16f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,15,12),(Tribe.Matak,UnitRole.Brave,32,16)},4752);
        var person=sim.Brave;
        person.SetLife(10000);
        var foe=sim.Enemies[1];foe.SetLife(4000);
        var caster=sim.Enemies[0];
        DwellingSite house=null;
        if(order is "roof" or "redirect-roof" or "redirect-house" or "redirect-tower")
        {
            var owner=order is "redirect-house" or "redirect-tower" ? Tribe.Blue : Tribe.Matak;
            int model=order=="redirect-tower" ? 4 : 1;
            house=sim.PlaceSettlementPlan(owner,model,32,22);
            var hut=house.Construction;
            hut.Wood=hut.RequiredWood;hut.Stage=4;
            field.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,model);
            sim.Tick();
        }
        bool accepted=order switch {
            "roof"=>sim.Orders.OrderBuildingAttack(person,house.Walls),
            "attack"=>sim.Orders.OrderAttack(person,foe),
            "queue"=>sim.Orders.IssueCommandList(person,new[]{new FollowerCommand(FollowerAction.Walk,32,22),
                new FollowerCommand(FollowerAction.Walk,36,22)}),
            _=>sim.Orders.OrderGroundMove(person,32,22)
        };
        Require(accepted,"issued");
        if(spell==5)
        {
            // The real rival cast path calls BeginSwarm after the AI selects a target.
            typeof(IslandSimulation).GetMethod("BeginSwarm",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(sim,new object[]{caster,18f,16f});
            caster.X=48;caster.Z=40;
        }
        else
        {
            sim.GrantHeadShot(8);
            Require(sim.Orders.CastSpell(8,18,16),"paid Firestorm");
        }
        bool panic=false,changed=false,complete=false;
        for(int i=0;i<1400 && !complete;i++)
        {
            sim.Tick();
            if(person.IsPanicking)
            {
                panic=true;
                if(order=="roof")Require(!person.HittingBuilding,"struck the roof while fleeing");
                if(order=="queue")Require(person.CommandList!=null,"lost remaining waypoints");
                if((order=="replace" || order.StartsWith("redirect-")) && !changed && !person.GroundShoved)
                {
                    Require(!sim.Orders.OrderAttack(person,person) && person.IsPanicking,"invalid self-attack interrupted fear");
                    bool replacement=order switch {
                        "redirect-attack"=>sim.Orders.OrderAttack(person,foe),
                        "redirect-roof"=>sim.Orders.OrderBuildingAttack(person,house.Walls),
                        "redirect-house" or "redirect-tower"=>sim.Orders.OrderEnterDwelling(person,house),
                        _=>sim.Orders.OrderGroundMove(person,11,26)
                    };
                    Require(replacement,"replacement command");
                    Require(!person.IsPanicking,"accepted order left the fleeing pose active");
                    changed=true;
                }
                continue;
            }
            if(!panic || !person.IsAlive || person.IsAirborne || person.GroundShoved) continue;
            bool At(float x,float z)=>Math.Abs(person.X-x)<1 && Math.Abs(person.Z-z)<1;
            complete=order switch{
                "roof"=>person.HittingBuilding && house.Walls.Damage>0,
                "attack"=>person.AttackTarget==foe && person.InCombat,
                "queue"=>At(36,22) && person.CommandList==null,
                "redirect-attack"=>changed && person.AttackTarget==foe && person.InCombat,
                "redirect-roof"=>changed && person.HittingBuilding && house.Walls.Damage>0,
                "redirect-house" or "redirect-tower"=>changed && person.Residence==house && person.Sheltered,
                "replace"=>changed && At(11,26) && !person.HasDestination,
                _=>At(32,22) && !person.HasDestination
            };
        }
        Require(complete,"recovered with "+person.Life+" life at "+person.X+","+person.Z+" goal "+person.GoalX+","+person.GoalZ+" panicked "+panic);
        void Require(bool result,string detail)
        {
            if(!result)throw new InvalidOperationException($"Panic {spell} {order} {detail} at {sim.TickNumber}");
        }
    }
}
