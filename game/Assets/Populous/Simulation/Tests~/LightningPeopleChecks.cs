using System;
using System.IO;
using PopulousRemake;

internal static class LightningPeopleChecks
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException("Lightning hit: " + message);
    }

    private static IslandSimulation Ready()
    {
        var field = new Program.Field(128);
        for (int z = 0; z < 128; z++)
        for (int x = 0; x < 128; x++) field.SetHeight(x, z, 75);
        field.Buildings.Add(110, 120, 512);
        var sim = new IslandSimulation(field, 4, 120, 9, 118);
        sim.StartCentralWorship(9,119,110,120, lightningOccurrences: 1);
        Check(sim.OrderWorship(sim.Brave, WorshipSite.Lightning), "initial prayer");
        for (int i = 0; i < 400 && sim.LightningCharges == 0; i++) sim.Tick();
        Check(sim.LightningCharges == 1, "authentic head inventory");
        sim.StartVaultGuard(127, 125);
        while (sim.TickNumber % 8 != 0) sim.Tick();
        return sim;
    }

    private static LightningStrike Aim(IslandSimulation sim, float x, float z)
    {
        LightningStrike result = null;
        sim.LightningStarted += s => result = s;
        Check(sim.CastLightning(x, z) && result != null, "acceptance");
        return result;
    }

    private static void TickTo(IslandSimulation sim, int turn)
    {
        while (sim.TickNumber < turn) sim.Tick();
    }

    private static void CheckBlast(int rawX, int rawZ, int firstPulse)
    {
        var sim = Ready();
        var guard = sim.VaultGuard;
        int life = guard.Life;
        var cast = Aim(sim, guard.X + rawX / 512f, guard.Z + rawZ / 512f);
        for (int i = 0; i < 18; i++)
        {
            sim.Tick();
            int wave = sim.TickNumber - cast.ImpactTurn;
            if (wave >= firstPulse && wave <= 3) life -= 50;
            // In the original guard-256 recording turn 176 is airborne. The first
            // regeneration pulse must wait until the guard has also finished sliding.
            if (sim.TickNumber % 8 == 0 && !guard.IsAirborne && !guard.GroundShoved && life < guard.MaxLife) life += 4;
            Check(guard.Life == life, $"offset ({rawX},{rawZ}), pulse {wave} expected {life}, got {guard.Life}");
        }
    }

    private static void RidgeWave(bool friendly, int offsetX, int offsetZ)
    {
        var field = new Program.Field(128);
        for (int z=0;z<128;z++)
            for (int x=0;x<128;x++) field.SetHeight(x,z,512);
        if (!friendly && offsetX==600) CheckDirectTrace(field,"flat",UnitRole.Brave,180,50);
        const int cx=27,cz=61;
        var sim=IslandSimulation.CreateSkirmish(field,new[]{(UnitRole.Warrior,70,70)},4752);
        for (int i=0;i<55;i++)sim.Tick();
        sim.Shaman.X=cx-3;sim.Shaman.Z=cz;
        var person=friendly ? sim.Brave : sim.Enemies[0];
        person.X=cx+offsetX/512f;person.Z=cz+offsetZ/512f;
        person.SetLife(4000);
        var strike=Aim(sim,cx,cz);
        TickTo(sim,strike.ImpactTurn);
        float x0=person.X,z0=person.Z;
        int[] travel=friendly ? new[]{0,0,154,228} : new[]{154,424,748,881};
        int[] height=friendly ? new[]{0,0,40,0} : new[]{40,32,0,0};
        for (int i=0;i<travel.Length;i++)
        {
            sim.Tick();
            int x=(int)Math.Round((person.X-x0)*512),z=(int)Math.Round((person.Z-z0)*512);
            int expectedX=Math.Sign(offsetX)*travel[i],expectedZ=Math.Sign(offsetZ)*travel[i];
            int life=friendly ? 4000 : 4000-50*Math.Min(i+1,3);
            Check(x==expectedX && z==expectedZ && person.AirHeight==height[i] && person.Life==life,
                $"flat side wave {friendly} ({offsetX},{offsetZ}) +{i+1}: ({x},{z}) height {person.AirHeight} life {person.Life}, expected ({expectedX},{expectedZ}) {height[i]} {life}");
        }
    }

    private static void CheckDirectTrace(Program.Field field,string terrain,UnitRole role,int dx,int dz,bool friendly=false)
    {
        var sim=IslandSimulation.CreateSkirmish(field,new[]{(role==UnitRole.Wildman ? UnitRole.Brave : role,70,70)},4752);
        if (role==UnitRole.Wildman) sim.StartWildmen(new[]{(70f,60f)});
        for (int i=0;i<55;i++) sim.Tick();
        sim.Shaman.X=24;sim.Shaman.Z=61;
        var person=role==UnitRole.Wildman ? sim.Wildmen[0].Body : friendly ? sim.Brave : sim.Enemies[0];
        var strike=Aim(sim,27,61);
        TickTo(sim,strike.CloudTurn-1);
        person.X=27+dx/512f;person.Z=61+dz/512f;
        int samples=0;
        foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"Fixtures","lightning-direct-4752.csv")))
        {
            var row=line.Split(',');
            if (row[0]!=terrain) continue;
            int age=int.Parse(row[1]);
            Check(age==samples++,$"{terrain} missing native turn {age}");
            TickTo(sim,strike.CloudTurn+age);
            int x=(int)Math.Round((person.X+.5f)*512)&65535,z=(int)Math.Round((person.Z+.5f)*512)&65535;
            int altitude=TerrainSurface.SpellAltitude(field,person.X,person.Z)+(int)person.LightningBodyHeight;
            Check(person.Life==0 && x==int.Parse(row[2]) && altitude==int.Parse(row[3]) &&
                z==int.Parse(row[4]) && person.LightningDraw==int.Parse(row[5]),
                $"{terrain} direct strike +{age} expected {line}, got {x},{altitude},{z},{person.LightningDraw}");
        }
        Check(samples==18,$"{terrain} must contain all 18 turns, got {samples}");
    }

    internal static void CheckRidge(Program.Field land)
    {
        CheckDirectTrace(land,"Inferno",UnitRole.Brave,180,50);
        CheckDirectTrace(land,"ally",UnitRole.Brave,180,50,true);
        CheckDirectTrace(land,"center",UnitRole.Brave,0,0);
        CheckDirectTrace(land,"warrior",UnitRole.Warrior,100,-150);
        CheckDirectTrace(land,"preacher",UnitRole.Preacher,-155,120);
        CheckDirectTrace(land,"firewarrior",UnitRole.Firewarrior,50,-220);
        CheckDirectTrace(land,"spy",UnitRole.Spy,100,50);
        CheckDirectTrace(land,"shaman",UnitRole.Shaman,100,50);
        CheckDirectTrace(land,"wild",UnitRole.Wildman,160,180);
        var sim=IslandSimulation.CreateSkirmish(land,new[]{(UnitRole.Brave,70,70)},4752);
        for (int tick=0;tick<55;tick++)sim.Tick();
        sim.Shaman.X=24;sim.Shaman.Z=61;
        var person=sim.Enemies[0];
        person.X=27+600/512f;person.Z=61;
        person.SetLife(4000);
        var strike=Aim(sim,27,61);
        TickTo(sim,strike.ImpactTurn);
        foreach (var expected in new[]{(14808,879,152),(15038,888,152),(15248,925,296),(15266,927,48)})
        {
            sim.Tick();
            int x=(int)Math.Round((person.X+.5f)*512);
            int y=TerrainSurface.SpellAltitude(land,person.X,person.Z)+(int)person.AirHeight;
            int draw=person.AirDraw>=0 ? person.AirDraw : person.GroundShoved ? 296 : 48;
            Check(x==expected.Item1 && y==expected.Item2 && draw==expected.Item3,
                $"ridge wave after Lightning {sim.TickNumber-strike.ImpactTurn}: ({x},{y},{draw}), expected {expected}");
        }
    }

    internal static void Run()
    {
        RidgeWave(false,600,0);
        RidgeWave(false,0,-600);
        RidgeWave(true,600,0);
        var sim = Ready();
        var guard = sim.VaultGuard;
        var brave = sim.Brave;
        int throwGuard = -1, throwBrave = -1, dieGuard = -1;
        sim.LightningThrowSoundDue += u =>
        {
            if (u == guard) throwGuard = sim.TickNumber;
            if (u == brave) throwBrave = sim.TickNumber;
        };
        sim.LightningDeathSoundDue += u => { if (u == guard) dieGuard = sim.TickNumber; };
        var cast = Aim(sim, guard.X + 255 / 512f, guard.Z + 255 / 512f);
        TickTo(sim, cast.CloudTurn - 1);
        Check(guard.IsAlive && brave.IsAlive, "damage before the cloud appeared");
        // Enter the cell after the projectile was fired, as in the original packed-cell probe.
        brave.X = guard.X;
        brave.Z = guard.Z;
        for (int age = 0; age < 18; age++)
        {
            sim.Tick();
            Check(guard.Life == 0 && guard.IsDying && brave.Life == 0 && brave.IsDying,
                  $"electrocution lifetime at {age}");
            if (age == 0) Check(guard.LightningDraw == 48 && brave.LightningDraw == 48, "contact draws");
            if (age == 1) Check(guard.LightningDraw == 776 && brave.LightningDraw == 776, "electrical flash draws");
            if (age == 2) Check(guard.LightningBodyHeight > 0 && guard.LightningDraw == 296 && brave.LightningBodyHeight == 0,
                                "different native launch times");
            if (age == 4) Check(brave.LightningBodyHeight > 0 && brave.LightningDraw == 296, "friendly airborne pose");
        }
        Check(throwGuard == cast.CloudTurn + 2 && throwBrave == cast.CloudTurn + 4 &&
              dieGuard == cast.CloudTurn + 17, "airborne/death sound turn");
        sim.Tick();
        Check(!guard.IsDying && !brave.IsDying && guard.LightningDraw == -1 && brave.LightningBodyHeight == 0,
              "body retirement");

        CheckBlast(256, 0, 1);
        CheckBlast(-257, 0, 1);
        CheckBlast(1024, 1024, 1);
        CheckBlast(1280, 0, 2);
        CheckBlast(1536, 1536, 2);
        CheckBlast(2048, 2048, 3);
        CheckBlast(2560, 0, 3);
        CheckBlast(3072, 0, 4);

        sim = Ready();
        guard = sim.VaultGuard;
        var miss = Aim(sim, guard.X, guard.Z);
        TickTo(sim, miss.CloudTurn - 1);
        guard.X = 0;  // Cross the map seam before the cloud reaches the original target cell.
        sim.Tick();
        Check(guard.IsAlive, "a moving guard was electrocuted outside the target cell");

        sim = Ready();
        guard = sim.VaultGuard;
        var weak = Aim(sim, guard.X + 2, guard.Z);
        TickTo(sim, weak.ImpactTurn);
        guard.Life = 70;
        sim.Tick();
        Check(guard.IsAlive && guard.Life <= 24, "first blast pulse against injured guard");
        sim.Tick();
        Check(guard.IsDying && guard.LightningDraw == -1, "ordinary fatal blast pose");
        sim.Tick();
        Check(!guard.IsDying && !guard.IsAlive, "fatal blast retirement");

        sim = Ready();
        int shamanLife = sim.Shaman.Life, braveLife = sim.Brave.Life;
        sim.Shaman.Life = 0;
        Check(sim.CheckLightningTarget(sim.Shaman.X, sim.Shaman.Z) == IslandSimulation.CastTarget.Blocked,
              "a dead Shaman could initiate Lightning");
        sim.Shaman.Life = shamanLife;
        var self = Aim(sim, sim.Shaman.X, sim.Shaman.Z);
        sim.Brave.X = sim.Shaman.X + 1;
        sim.Brave.Z = sim.Shaman.Z;
        TickTo(sim, self.ImpactTurn + 4);
        Check(sim.Shaman.Life == shamanLife && sim.Brave.Life == braveLife, "self hit and friendly blast immunity");

        sim = Ready();
        var coop = Aim(sim, sim.VaultGuard.X, sim.VaultGuard.Z);
        TickTo(sim, coop.CloudTurn - 1);
        sim.Brave.X = sim.VaultGuard.X;
        sim.Brave.Z = sim.VaultGuard.Z;
        TickTo(sim, coop.CloudTurn + 4);
        int deathsAfterReset = 0;
        sim.LightningDeathSoundDue += _ => deathsAfterReset++;
        sim.SetCoopRoster(true);
        TickTo(sim, coop.CloudTurn + 20);
        Check(sim.Brave.IsAlive && !sim.Brave.IsDying && sim.Brave.LightningDraw == -1 &&
              sim.Brave.LightningBodyHeight == 0 && deathsAfterReset == 0, "co-op retained campaign electrocution");
        Console.WriteLine("Lightning on people: guard and friendly body timing, seam boundaries, three blast masks and self aim passed.");
    }
}
