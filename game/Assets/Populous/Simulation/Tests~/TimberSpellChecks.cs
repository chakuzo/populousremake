using System;
using System.Linq;
using PopulousRemake;

internal static class TimberSpellChecks
{
    internal static void Run()
    {
        foreach (int model in new[]{2,3})
        {
            Shot(model,10.49f,10.49f,true);
            Shot(model,10.5f,10,false);
            Shot(model,9.5f,9.5f,true);
            Shot(model,9.49f,10,false);
        }
        Shot(16,10,10,true);
        Earthquake();
        Whirlwind(false);
        Whirlwind(true);
        Console.WriteLine("Whirlwind strips living trees and returns loose wood to its landing cell.");
        Console.WriteLine("Blast and Lightning ignite timber in the struck map cell. Volcano burns timber when lava arrives.");
    }

    private static void Earthquake()
    {
        var land=new Program.Field(48);
        for (int z=0;z<48;z++)
        for (int x=0;x<48;x++) land.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(land,7,12,new[]{(6f,8f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,40,40)},4752);
        sim.StartDwellings(from x in Enumerable.Range(11,7) from z in Enumerable.Range(9,7) select (x,z,400));
        sim.Orders.SetSpellCharging(14,false);
        sim.GrantHeadShot(14);
        if (!sim.Orders.CastSpell(14,14,12)) throw new InvalidOperationException("Earthquake cast failed");
        bool sank=false,burned=false;
        for (int i=0;i<230;i++)
        {
            sim.Tick();
            foreach (var tree in sim.WoodSources)
            {
                if (tree.Burning) burned=true;
                if (tree.SinkTurn<0) continue;
                int age=sim.TickNumber-tree.SinkTurn;
                if (tree.Wood!=(age<32 ? 400 : 0) || tree.SaplingTurn>=0 || !tree.Unavailable)
                    throw new InvalidOperationException("Flooded tree failed its 32-turn withdrawal");
                if (age==32) sank=true;
            }
        }
        if (!sank || !burned) throw new InvalidOperationException("Fault did not produce both submerged and burned trees");
    }

    private static void Whirlwind(bool sea)
    {
        var land=new Program.Field(48);
        for (int z=0;z<48;z++)
        for (int x=0;x<48;x++)
            land.SetHeight(x,z,sea && (Math.Abs(x-10)>2 || Math.Abs(z-10)>2) && !(x<=8 && z>=8 && z<=11) && !(x>=37 && z>=37) ? 0 : 384);
        var sim=IslandSimulation.CreateFourTribeMatch(land,6,10,new[]{(5f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,38,38)},4752);
        sim.StartDwellings(new[]{(10,10,400),(38,32,300)});
        sim.AddLooseTimber(10,10,900);
        var tree=sim.WoodSources[0];
        var pile=sim.WoodSources.Last();
        sim.Orders.SetSpellCharging(4,false);
        sim.GrantHeadShot(4);
        if (!sim.Orders.CastSpell(4,10,10)) throw new InvalidOperationException("Whirlwind cast failed");
        int thrown=0, peak=0, lastStrip=-1, airborneTurns=0;
        bool lifted=false, landed=false;
        for (int i=0;i<350;i++)
        {
            sim.Tick();
            if (sim.Uprooted.Count>0)
            {
                var t=sim.Uprooted[0];
                if (sim.Uprooted.Count!=1 || t.Tree!=tree || t.Tree.Wood!=0 ||
                    t.Tree.WindCrown!=160 || sim.TickNumber-t.Start!=airborneTurns)
                    throw new InvalidOperationException("Incorrect uprooted crown");
                airborneTurns++;
            }
            foreach (var b in sim.WindBranches)
            {
                if (b.Age==0) { thrown++;lastStrip=sim.TickNumber; }
                if (b.Age>=8 || b.Altitude-384!=396*b.Age-64*b.Age*(b.Age-1))
                    throw new InvalidOperationException("Tumbling branch altitude or lifetime drifted");
            }
            if (pile.Flight!=null)
            {
                lifted=true;
                peak=Math.Max(peak,pile.Flight.Altitude-384);
                if (sim.OrderGatherWood(sim.Brave,pile)) throw new InvalidOperationException("Reserved flying pile");
            }
            else if (lifted) landed=true;
        }
        if (thrown!=4 || airborneTurns!=Uprooting.Lifetime || tree.Wood!=0 || tree.SaplingTurn!=lastStrip+4000 || sim.WoodSources[1].Wood!=300)
            throw new InvalidOperationException("Whirlwind tree stripping failed "+thrown);
        if (!landed || peak<1800 || peak>2400 || pile.Wood!=(sea ? 0 : 900) || pile.X==10 && pile.Z==10 ||
            (TerrainSurface.SpellAltitude(land,pile.X,pile.Z)<=land.WaterHeight)!=sea ||
            (!sea && !sim.OrderGatherWood(sim.Brave,pile)))
            throw new InvalidOperationException("Whirlwind pile landing failed on "+(sea ? "water" : "dry ground")+" at "+pile.X+","+pile.Z);
    }

    private static void Shot(int model,float x,float z,bool hits)
    {
        var land=new Program.Field(48);
        for(int iz=0;iz<48;iz++)for(int ix=0;ix<48;ix++) land.SetHeight(ix,iz,384);
        var sim=IslandSimulation.CreateFourTribeMatch(land,6,10,new[]{(5f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,38,38)},4752);
        sim.StartDwellings(new[]{(10,10,310),(11,10,300),(38,32,310)});
        sim.AddLooseTimber(10,10,900);
        var tree=sim.WoodSources[0];
        var pile=sim.WoodSources.Last();
        sim.Orders.SetSpellCharging(model,false);
        sim.GrantHeadShot(model);
        if(!sim.Orders.CastSpell(model,x,z))throw new InvalidOperationException("Timber fixture could not cast "+model);
        int ignited=-1;
        sim.TimberIgnited+=w=>{if(w==tree)ignited=sim.TickNumber;};
        for(int i=0;i<350;i++)
        {
            sim.Tick();
            if (ignited>=0 && sim.TickNumber==ignited+1 && (pile.Wood!=100 || tree.Wood!=306))
                throw new InvalidOperationException("First scenery processing turn after spell "+model+", "+tree.Wood+"/"+pile.Wood);
            if (ignited>=0 && sim.TickNumber==ignited+2 && pile.Wood!=0)
                throw new InvalidOperationException("Burning loose pile persisted");
        }
        if ((ignited>=0)!=hits || tree.Wood!=(hits ? 0 : 310) || pile.Wood!=(hits ? 0 : 900) || sim.WoodSources[2].Wood!=310)
            throw new InvalidOperationException("Spell "+model+" at "+x+","+z+" affected the wrong timber");
        if(hits && (tree.SaplingTurn<=sim.TickNumber || sim.SpellShots(model)!=0))
            throw new InvalidOperationException("Missing dormancy or shot debit");
    }
}
