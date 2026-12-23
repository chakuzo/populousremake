using System;
using System.Linq;
using PopulousRemake;

internal static class EscortChecks
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Shaman guards: " + reason);
    }

    internal static void Run()
    {
        var field = new Program.Field(32);
        for (int z = 0; z < field.Size; z++)
        for (int x = 0; x < field.Size; x++) field.SetHeight(x,z,248);
        var sim = IslandSimulation.CreateFourTribeMatch(field,30,14,
            Enumerable.Range(0,12).Select(i => (28f+i%4,11f+i/4)).ToArray(),
            new[] { (Tribe.Dakini, UnitRole.Warrior, 13,13), (Tribe.Dakini, UnitRole.Shaman,14,13) },4752);
        var enemy = sim.Enemies.First(e => e.Role==UnitRole.Warrior);
        var redShaman = sim.Enemies.First(e => e.Role==UnitRole.Shaman);
        Check(!sim.OrderGuardShaman(sim.Shaman,sim.Shaman) && !sim.OrderGuardShaman(sim.Brave,redShaman),"ownership");
        foreach (var guard in sim.Braves) Check(sim.OrderGuardShaman(guard,sim.Shaman),"twelve assigned");
        Check(sim.OrderGuardShaman(sim.Brave,sim.Shaman) && !sim.IsIdleBrave(sim.Brave),"repeated order or idle recruitment");
        void Tick(int turns) { while (turns-- > 0) sim.Tick(); }
        (double radius, double angle) Slot(SimUnit person)
        {
            double dx = GridRoutes.Delta(sim.Shaman.X,person.X,field.Size);
            double dz = GridRoutes.Delta(sim.Shaman.Z,person.Z,field.Size);
            return (Math.Sqrt(dx*dx+dz*dz)*512,(Math.Atan2(dx,dz)*1024/Math.PI+2048)%2048);
        }
        void Formation()
        {
            var slots = sim.Braves.Where(p => p.GuardedShaman==sim.Shaman).Select(Slot).OrderBy(s=>s.angle).ToArray();
            foreach (var (radius,_) in slots) Check(Math.Abs(radius-200)<3,$"native radius 200, observed {radius:F1}");
            for (int i=0;i<slots.Length;i++)
            {
                double gap=(slots[(i+1)%slots.Length].angle-slots[i].angle+2048)%2048;
                Check(Math.Abs(gap-2048.0/slots.Length)<3,"equal native angles");
            }
        }
        Tick(130);
        Formation();
        var before = Slot(sim.Brave);
        Tick(1);
        double angleStep=(Slot(sim.Brave).angle-before.angle+2048)%2048;
        Check(Math.Abs(angleStep-56)<2 && sim.Brave.IsMoving,"native angular stride and walk pose");
        Check(sim.OrderMove(sim.Shaman,3,14),"moving Shaman");
        Tick(80);
        Formation();
        Check(Math.Abs(GridRoutes.Delta(3,sim.Shaman.X,field.Size))<.5f,"followed across seam");
        Check(sim.OrderMove(sim.Brave,5,17) && sim.Brave.GuardedShaman==null,"individual move release");
        Tick(40);
        Formation();
        Check(sim.ReleaseShamanGuards(sim.Shaman)==11 && sim.ReleaseShamanGuards(sim.Shaman)==0,"squad release");
        Check(sim.OrderGuardShaman(enemy,redShaman) && sim.ReleaseShamanGuards(redShaman)==1,"red squad");

        foreach (var guard in sim.Braves) sim.OrderGuardShaman(guard,sim.Shaman);
        Tick(75);
        enemy.X=sim.Shaman.X+2.7f;enemy.Z=sim.Shaman.Z;
        Check(sim.OrderTribalAttack(enemy,sim.Shaman),"incoming attack");
        int first=sim.TickNumber+25;
        while (sim.Brave.EscortTarget==null && sim.TickNumber<first) sim.Tick();
        Check(sim.Braves.All(p=>p.EscortTarget==enemy && p.AttackTarget==enemy),"squad intercepted together");
        Check(!sim.Shaman.InCombat && !sim.Shaman.IsAirborne,"interception before reaching the Shaman");
        enemy.X=sim.Shaman.X+7;enemy.Z=sim.Shaman.Z+2;
        sim.OrderGuardShaman(enemy,redShaman);
        Tick(42);
        Check(sim.Braves.All(p=>p.EscortTarget==null && p.GuardedShaman==sim.Shaman),"broke pursuit and reformed");
        Formation();
        Check(sim.OrderAttack(sim.Brave,enemy) && sim.Brave.GuardedShaman==null,"explicit attack release");
        sim.DamagePerson(sim.Shaman,30000);
        Tick(1);
        Check(sim.Braves.All(p=>p.GuardedShaman==null),"released on Shaman death");
        Console.WriteLine("Shaman guard formation, orbit, interception, regroup, explicit release and death passed.");
    }
}
