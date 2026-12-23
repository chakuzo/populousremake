using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class PrisonChecks
{
    private static void Check(bool condition,string description)
    {
        if (!condition) throw new InvalidOperationException("Prison rescue: "+description);
    }

    internal static void Run(string level=null)
    {
        var world=new Program.Field(128){CellNavigation=true};
        if (level==null)
        {
            for (int z=0;z<128;z++)
            for (int x=0;x<128;x++) world.SetHeight(x,z,405);
        }
        else
        {
            using var reader=new BinaryReader(File.OpenRead(level));
            for (int z=0;z<128;z++)
            for (int x=0;x<128;x++) world.SetHeight(x,z,reader.ReadUInt16());
            TerrainSurface.PrepareCoast(world);
        }
        world.Buildings.Add(58,9,0);
        var sim=IslandSimulation.CreatePrisonRescue(world,58,9,Tribe.Chumara,4752);
        var prison=sim.Prison;
        var captive=sim.Shaman;
        Check(prison.Name=="Prison" && prison.Owner==Tribe.Chumara && prison.MaxDurability==22000,"authored captive and prison");
        var health=captive.Life;
        Check(!sim.CastBlast(60,10) && !sim.Orders.OrderBuildingAttack(captive,prison) &&
            !sim.Orders.OrderMove(captive,61,12) && !sim.OrderStop(captive),
            "captive accepted a player order");
        bool paced=false;
        for(int i=0;i<120;i++)
        {
            sim.Tick();
            paced|=captive.PrisonWalking;
            Check(captive.Imprisoned && !captive.HasDestination && Math.Abs(captive.X-58)<1 && Math.Abs(captive.Z-9)<1,
                "captive left the bars early");
        }
        Check(paced,"captive walk");
        foreach (var brave in sim.Braves) Check(sim.Orders.OrderBuildingAttack(brave,prison),"right-click prison order");
        int start=sim.TickNumber;
        var firstBlows=new int[sim.Braves.Count];
        while (!prison.Destroyed && sim.TickNumber<start+1400)
        {
            sim.Tick();
            for (int i=0;i<firstBlows.Length;i++)
                if (firstBlows[i]==0 && sim.Braves[i].HittingBuilding) firstBlows[i]=sim.TickNumber-start;
        }
        Check(prison.Destroyed && captive.Imprisoned && !world.Buildings.Contains(58,9),"wall destroyed and footprint released");
        sim.Tick();sim.Tick();
        Check(captive.Imprisoned,"release pose ended early");
        sim.Tick();
        Check(!captive.Imprisoned && captive.Life==health && !captive.HasDestination && sim.Orders.OrderMove(captive,61,12),
            "living Shaman released and accepted a fresh command");
        for(int i=0;i<140 && captive.HasDestination;i++) sim.Tick();
        Check(!captive.HasDestination && GridRoutes.Nearest(captive.X,world.Size)==61 && GridRoutes.Nearest(captive.Z,world.Size)==12 &&
            !sim.SkirmishEnded && sim.CastBlast(63,12),
            $"rescued Shaman at ({captive.X},{captive.Z}), goal ({captive.GoalX},{captive.GoalZ}), walking={captive.IsMoving}, target={sim.CheckBlastTarget(63,12)}");
        var boundary=IslandSimulation.CreatePrisonRescue(world,58,9,Tribe.Chumara,4752);
        boundary.Prison.Hit(21999);
        boundary.Tick();Check(!boundary.Prison.Destroyed,"premature rescue at 21999");
        boundary.Prison.Hit(1);boundary.Tick();
        Check(boundary.Prison.Destroyed,"22000 damage failed to open the cage");
        var healing=new DakiniBuilding(world,19,58,9,owner:Tribe.Chumara);
        healing.Hit(22000);healing.Advance(4);
        Check(!healing.Destroyed && healing.Damage==21999,"prison recovery must precede the threshold check on every fourth turn");
        CheckRangedRescue(world);
        CheckSpecialistContact(world,UnitRole.Shaman,10);
        CheckSpecialistContact(world,UnitRole.Spy,7);
        Console.WriteLine($"Six Blue Braves began striking the Chumara prison on {string.Join(",",firstBlows.OrderBy(t=>t))} and freed the Shaman after {prison.LastLossTurn-start} turns. She accepted a move after the three-turn release and cast from dry ground.");
    }

    private static void CheckRangedRescue(Program.Field world)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(world,110,16,new[]{(111f,17f)},
            new[]{(Tribe.Matak,UnitRole.Firewarrior,57,12),(Tribe.Matak,UnitRole.Shaman,66,15)},4752);
        sim.StartBuildingAttacks(new[]{(19,58,9)},4752);
        var shooter=sim.Enemies[0];
        var prison=sim.DakiniBuildings[0];
        Check(sim.OrderBuildingAttack(shooter,prison),"Firewarrior failed to target the cage");
        int shots=0,lastHit=-1;
        sim.FirewarriorWallHit+=shot=>
        {
            Check(shot.Shooter==shooter && shot.Wall==prison,"wrong ranged target");
            Check(shots==0 ? prison.Damage==100 : sim.TickNumber-lastHit==28,"Firewarrior cage damage or cadence");
            shots++;
            lastHit=sim.TickNumber;
        };
        for(int i=0;i<95;i++) sim.Tick();
        Check(shots==4 && !shooter.HittingBuilding,
            $"Firewarrior fired {shots} times by {sim.TickNumber}, last hit {lastHit}, wall damage {prison.Damage}, shooter at ({shooter.X},{shooter.Z}) with {shooter.Life} life, battle ended={sim.SkirmishEnded}");
    }

    private static void CheckSpecialistContact(Program.Field world,UnitRole role,int damagePerTurn)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(world,110,16,new[]{(111f,17f)},
            new[]{(Tribe.Matak,UnitRole.Spy,66,15),(Tribe.Matak,UnitRole.Shaman,63,18)},4752);
        sim.StartBuildingAttacks(new[]{(19,58,9)},4752);
        var attacker=role==UnitRole.Shaman ? sim.Shaman : sim.Enemies[0];
        attacker.X=57;attacker.Z=12;
        var prison=sim.DakiniBuildings[0];
        Check(sim.Orders.OrderBuildingAttack(attacker,prison),role+" prison order");
        while(!attacker.HittingBuilding && sim.TickNumber<100) sim.Tick();
        int damage=prison.Damage;
        for(int i=0;i<16;i++) sim.Tick();
        Check(attacker.HittingBuilding && attacker.BuildingDraw==(role==UnitRole.Shaman ? 424 : 88) &&
            prison.Damage-damage==16*damagePerTurn-4,role+" prison contact pose and sustained damage");
    }
}
