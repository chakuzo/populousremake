using System;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void AlliedMagic()
    {
        // Compare the same impact on an ally and on an independent opponent.
        // Include Blue as both a target and a caster, and the highest seat.
        foreach(int shooter in new[]{0,1,6,7})
        foreach(int model in new[]{2,3})
        foreach(bool friendly in new[]{true,false})
        {
            int target=(shooter+1)%8;
            var slots=Roster(8,8);
            slots[shooter]=slots[shooter].With(team:8);
            if(friendly)slots[target]=slots[target].With(team:8);
            var (sim,_)=World(new ShoreRules(slots));
            sim.SetViewer((Tribe)target);
            var hero=sim.Leader;
            var guard=sim.MyPeople[0];
            sim.SetViewer((Tribe)shooter);
            sim.GrantHeadShot(model);
            var aim=ShoreMap.Classic.Camp(slots[shooter].Start,0,Math.Min(7,(int)sim.PlayerSpellRange(model)));
            int impact=-1;
            sim.BlastStarted+=shot=>impact=shot.ImpactTurn;
            sim.LightningStarted+=strike=>impact=strike.ImpactTurn;
            string trace=$"spell {model} from {shooter} to {target}, allied {friendly}";
            Check(sim.Orders.CastSpell(model,aim.x,aim.z),trace+" order");
            Check(impact is >1 and <100,trace+" release "+impact);
            while(sim.TickNumber<impact-2)sim.Tick();
            // Place both after release, before the first pulse. The hero
            // is in the exact target square, the guard one square to the side.
            hero.X=aim.x;hero.Z=aim.z;
            guard.X=aim.x+1;guard.Z=aim.z;
            int life=hero.Life,hp=guard.Life;
            while(sim.TickNumber<impact+2)sim.Tick();
            Check((hero.Life==life)==friendly,trace+" Shaman hit");
            Check((guard.Life==hp)==friendly,trace+" splash");
            if(friendly)Check(!hero.IsAirborne && !hero.GroundShoved,trace+" allied launch");
        }
        Console.WriteLine("Allied and hostile Blast and Lightning impacts across the seating order.");
    }
}
