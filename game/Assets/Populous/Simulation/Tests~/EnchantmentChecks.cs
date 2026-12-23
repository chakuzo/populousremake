using System;
using System.Linq;
using PopulousRemake;

internal static class EnchantmentChecks
{
    private static IslandSimulation Match()
    {
        var land = new Program.Field(32);
        for (int z=0;z<32;z++)
        for (int x=0;x<32;x++) land.SetHeight(x,z,256);
        return IslandSimulation.CreateFourTribeMatch(land,29,6,
            new[] { (0f,6f),(.15f,6f),(.3f,6f),(.45f,6f),(.6f,6f),(.75f,6f),(.9f,6f),(2f,6f) },
            new[]{ (Tribe.Dakini,UnitRole.Shaman,1,8),(Tribe.Dakini,UnitRole.Warrior,0,6),
                (Tribe.Matak,UnitRole.Shaman,2,9) },4752);
    }

    private static void Check(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException("Enchantment: "+message);
    }
    private static void Advance(IslandSimulation sim,int end)
    {
        while (sim.TickNumber<end) sim.Tick();
    }

    private static void CheckDeflection(int model,float offset,bool shouldReflect,bool chain=false,bool friendly=false)
    {
        const int size=32;
        var land=new Program.Field(size);
        for(int z=0;z<size;z++)
        for(int x=0;x<size;x++) land.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(land,29,6,new[]{(0f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,5,8),(Tribe.Dakini,UnitRole.Brave,0,6),
                  (Tribe.Matak,UnitRole.Brave,12,15)},4752);
        var guard=friendly ? sim.Braves[0] : sim.Enemies[1];
        if(friendly) sim.GrantHeadShot(19);
        Check(sim.CastEnchantment(19,guard.Tribe,0,6),"ordinary shield on defender");
        Advance(sim,20);
        Check(guard.IsShielded,"shield landed");
        // The unrelated onlooker stands within the targeted cell, including across the seam.
        var onlooker=sim.Enemies[2];
        onlooker.X=.18f; onlooker.Z=6;
        int life=onlooker.Life;
        BlastShot blast=null;
        FollowerSpellCast wind=null;
        SwarmCast swarm=null;
        sim.BlastStarted+=s=>blast=s;
        sim.HazardStarted+=s=>wind=s;
        sim.SwarmStarted+=s=>swarm=s;
        int Due()=>blast?.ImpactTurn ?? wind?.ImpactTurn ?? swarm.ImpactTurn;
        float X()=>blast?.TargetX ?? wind?.X ?? swarm.TargetX;
        float Z()=>blast?.TargetZ ?? wind?.Z ?? swarm.TargetZ;
        void Pin(float x,float z){guard.X=GridRoutes.Wrap(x,size);guard.Z=GridRoutes.Wrap(z,size);}
        void Through(int turn,float x,float z)
        {
            while(sim.TickNumber<turn){Pin(x,z);sim.Tick();}
        }
        float Distance(float ax,float az,float bx,float bz)
        {
            float dx=GridRoutes.Delta(ax,bx,size),dz=GridRoutes.Delta(az,bz,size);
            return (float)Math.Sqrt(dx*dx+dz*dz);
        }
        sim.GrantHeadShot(model);
        int stock=sim.SpellShots(model);
        Check(sim.Orders.CastSpell(model,0,6),"paid player cast");
        int Launch()=>blast?.LegLaunchTurn ?? (wind!=null ? wind.StartTurn+wind.Flight.LegStart : swarm.StartTurn+swarm.Flight.LegStart);
        int contact=Due();
        Through(contact,offset,6);
        Check((guard.ReflectedTurn==contact)==shouldReflect,"shield flash must follow actual contact");
        if(!shouldReflect)
        {
            Check(Due()==contact && sim.SpellShots(model)==stock-1,"plain arrival or friendly shield");
            return;
        }
        Check(sim.SpellShots(model)==stock,"the stock is held until the redirected shot lands");
        Check(Launch()==contact,"a redirected trail starts at the contact turn");
        int flight=model==2 ? 6 : 3;
        Check(Due()==contact+flight && Math.Abs(Distance(X(),Z(),0,6)-8)<.004f,
            "eight-cell deflection from the clicked point, model "+model);
        Check(onlooker.Life==life && !onlooker.IsAirborne && onlooker.Whirlwind==null,
            "no premature hit on unprotected person");
        if(chain)
        {
            float x=X(),z=Z();
            Through(Due(),x,z);
            Check(sim.SpellShots(model)==stock,"no debit on the second shield contact");
            Check(guard.ReflectedTurn==contact+flight && Launch()==guard.ReflectedTurn,"the second deflection resets trail and flash");
            Check(Due()==contact+2*flight && Math.Abs(Distance(X(),Z(),x,z)-8)<.004f,
                "a second hostile shield can redirect the same spell");
        }
        int landing=Due();
        Pin(5,11);
        // Catch the spell with an unprotected rival at the new destination.
        while(sim.TickNumber<landing+1)
        {
            if(!onlooker.IsAirborne && onlooker.Whirlwind==null && onlooker.Life==life)
            {
                var step=model==4 && sim.TickNumber==landing ?
                    LandBridgeFlight.OffsetAtAngle(sim.Hazards.Single(h=>h.Cast==wind).TravelAngle,120) : (0,0);
                onlooker.X=GridRoutes.Wrap(X()+step.Item1/512f,size);
                onlooker.Z=GridRoutes.Wrap(Z()+step.Item2/512f,size);
            }
            sim.Tick();
        }
        Check(Due()==landing && sim.SpellShots(model)==stock-1,"one debit for the whole cast");
        bool affected=model==2 ? onlooker.IsAirborne || onlooker.Life<life :
            model==4 ? onlooker.Whirlwind!=null : onlooker.Life<life || onlooker.IsPanicking;
        Check(affected,"ordinary final impact on other tribe, model "+model);
    }

    private static void CheckShelteredShield(int building,int vehicle,bool beforeEntering)
    {
        var land=new Program.Field(64){CellNavigation=true};
        for(int z=0;z<64;z++)
        for(int x=0;x<64;x++)
            land.SetHeight(x,z,vehicle==1 && x>=18 && x<=20 ? 0 : 256);
        var sim=IslandSimulation.CreateFourTribeMatch(land,14,18,new[]{(11f,19f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,14,23),(Tribe.Dakini,UnitRole.Brave,16,18)},4752);
        var guard=sim.Enemies[1];
        void Shield()
        {
            Check(sim.CastEnchantment(19,Tribe.Dakini,guard.X,guard.Z),"caster can aim at the occupant");
            Advance(sim,sim.TickNumber+22);
        }
        if(beforeEntering){Shield();Check(guard.IsShielded,"protected before entering");}
        if(vehicle!=0)
        {
            var craft=sim.LaunchVehicle(Tribe.Dakini,vehicle,18,18);
            Check(sim.OrderBoard(guard,craft),"board the vessel");
            for(int i=0;i<140 && guard.Boat!=craft;i++)sim.Tick();
            Check(guard.Boat==craft,"rider aboard");
        }
        else
        {
            sim.StartDwellings(Array.Empty<(int,int,int)>());
            var roof=sim.PlaceSettlementPlan(Tribe.Dakini,building,18,18);
            roof.Construction.Wood=roof.Construction.RequiredWood;
            roof.Construction.Stage=4;
            Check(sim.OrderEnterDwelling(guard,roof),"assign the shelter");
            for(int i=0;i<140 && !guard.Sheltered;i++)sim.Tick();
            Check(guard.Sheltered,"sheltered occupant");
        }
        bool exposed=building==4 || vehicle!=0;
        if(!beforeEntering) Shield();
        Check(guard.IsShielded==(beforeEntering || exposed),"shield reaches the exposed deck");
        BlastShot blast=null;sim.BlastStarted+=s=>blast=s;
        sim.GrantHeadShot(2);
        Check(sim.Orders.CastSpell(2,guard.X,guard.Z),"ordinary aimed cast on occupant");
        int first=blast.ImpactTurn;
        Advance(sim,first);
        Check(blast.ImpactTurn==first+(exposed ? 6 : 0),"deflection at tower or craft, ordinary impact at closed dwelling");
    }

    internal static void Run()
    {
        foreach(bool before in new[]{false,true})
        {
            CheckShelteredShield(1,0,before);
            CheckShelteredShield(4,0,before);
            CheckShelteredShield(0,1,before);
            CheckShelteredShield(0,3,before);
        }
        foreach(int spell in new[]{2,4,5})
        {
            CheckDeflection(spell,255f/512,true);
            CheckDeflection(spell,-.5f,true,true);
            CheckDeflection(spell,.5f,false);
            CheckDeflection(spell,-257f/512,false);
            CheckDeflection(spell,0,false,friendly:true);
        }
        foreach (int model in new[]{6,19})
        {
            var sim=Match();
            sim.SetSpellCharging(2,false);
            sim.SetSpellCharging(17,false);
            sim.SetSpellCharging(model,true);
            bool Active(SimUnit unit) => model==6 ? unit.IsInvisible : unit.IsShielded;
            Check(!sim.CastEnchantment(model,0,6) && !sim.CastEnchantment(12,0,6),"empty or wrong spell");
            while(sim.SpellShots(model)==0 && sim.TickNumber<7500) sim.Tick();
            Check(sim.SpellShots(model)==1 && sim.SpellCapacity(model)==4,"ordinary charge");
            FollowerSpellCast spell=null;
            sim.EnchantmentStarted += cast=>spell=cast;
            Check(sim.CastEnchantment(model,0,6) && !sim.CastEnchantment(model,0,6),"accept/lock");
            Advance(sim,spell.ImpactTurn);
            Check(sim.SpellShots(model)==0 && !sim.Braves.Any(Active),"arrival spend");
            sim.Tick();
            Check(sim.Braves.Count(Active)==6 && sim.Braves.Take(6).All(Active) &&
                !Active(sim.Shaman) && !sim.Enemies.Any(Active),"six allies across seam, ranks and immunity");
            var first=sim.Braves[0];
            int end=model==6 ? first.InvisibilityEnds : first.ShieldEnds;
            Check(sim.CastEnchantment(model,Tribe.Dakini,0,6),"rival casts");
            Check(sim.CastHypnotism(Tribe.Matak,0,6),"cross-tribe hypnosis");
            Advance(sim,sim.TickNumber+22);
            Check(model==6 ? first.IsAlive && sim.IsHypnotised(first)==false : !first.IsAlive,
                "hidden target/resolution on shielded target");
            if (model==6)
            {
                Advance(sim,end-1);
                Check(first.IsInvisible,"early reveal");
                sim.Tick();
                Check(!first.IsInvisible,"expiration");
            }
        }
        var duel=Match();
        Check(duel.CastEnchantment(19,Tribe.Dakini,0,6),"shielding respondent");
        Advance(duel,20);
        var warrior=duel.Enemies[1];
        int life=warrior.Life;
        Check(warrior.IsShielded && duel.CastBlast(0,6),"shielded Blast target");
        Advance(duel,50);
        Check(warrior.Life==life && !warrior.IsAirborne,"shield should prevent Blast impulse and damage");
        Check(duel.OrderTribalAttack(warrior,duel.Braves[0]),"melee still available");
        Advance(duel,100);
        Check(duel.Braves[0].Life<duel.Braves[0].MaxLife,"ordinary melee through shield");
        Console.WriteLine("Invisibility and Magical Shield passed charge/release, allegiance, six-target seam footprint, spell interactions, melee and expiry.");
    }
}
