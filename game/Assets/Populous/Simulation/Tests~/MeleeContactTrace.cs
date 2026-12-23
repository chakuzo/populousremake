using System;
using System.IO;
using PopulousRemake;

// Model-side counterpart to melee_contact.lua. Only observes state reached by a normal attack order.
internal static class MeleeContactTrace
{
    internal static void Write(string[] args)
    {
        if (args.Length != 5) throw new ArgumentException("--melee-trace dx dz seed output.csv");
        var land = new Program.Field(128);
        for (int z = 0; z < land.Size; z++)
        for (int x = 0; x < land.Size; x++) land.SetHeight(x, z, 256);
        var sim = IslandSimulation.CreateSkirmish(land, new[] { (UnitRole.Shaman, 8, 106) }, int.Parse(args[3]));
        var warrior = sim.Braves[0];
        var shaman = sim.Enemies[0];
        warrior.X = 8;
        warrior.Z = 106;
        shaman.X += int.Parse(args[1]) / 512f;
        shaman.Z += int.Parse(args[2]) / 512f;
        if (!sim.OrderAttack(warrior, shaman)) throw new InvalidOperationException("Duel order rejected");
        using var output = new StreamWriter(new FileStream(args[4], FileMode.CreateNew));
        output.WriteLine("turn,side,x,z,life,max_life,engaged,action");
        for (int turn = 0; turn <= 62; turn++)
        {
            Row("blue", warrior);
            Row("red", shaman);
            if (turn < 62) sim.Tick();
        }
        void Row(string side, SimUnit fighter)
        {
            int x = (int)Math.Round(512 * fighter.X + 256);
            int z = (int)Math.Round(512 * fighter.Z + 256);
            output.WriteLine(FormattableString.Invariant($"{sim.TickNumber},{side},{x},{z},{fighter.Life},{fighter.MaxLife},{(fighter.InCombat ? 1 : 0)},{fighter.CombatAction}"));
        }
    }
}
