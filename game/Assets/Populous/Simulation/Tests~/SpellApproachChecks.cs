using System;
using System.Threading;
using PopulousRemake;

internal static class SpellApproachChecks
{
    private const int Seed=1884901978;
    private static void Check(bool value,string message)
    {
        if (!value) throw new InvalidOperationException("Walk to cast: "+message);
    }

    internal static void Run(string map)
    {
        IslandSimulation Open() => InfernoChecks.LoadMatch(map,out _,seed:Seed);
        void Advance(IslandSimulation game,int turn) { while (game.TickNumber<turn) game.Tick(); }
        var sim=Open();
        var journal=sim.Orders.Journal=new InfernoJournal(Seed,false,new string('A',64));
        Advance(sim,182);
        Check(sim.SpellShots(2)==1 && sim.SpellShots(3)==0,"opening stock");
        Check(!sim.Orders.ApproachSpell(3,31,45,true) && !sim.Orders.ApproachSpell(2,float.NaN,45,true) &&
            !sim.Orders.ApproachSpell(2,31,32,true),"cold, invalid, or immediate target accepted a walk");
        Check(sim.Orders.ApproachSpell(2,31,45,true),"out-of-range Blast");
        Advance(sim,207);
        Check(sim.ApproachingSpell && sim.Shaman.Z>30 && sim.SpellShots(2)==1 && journal.CommandCount==1,"premature release");
        journal.SavedTurn=sim.TickNumber;
        journal.SavedState=sim.InfernoStateFingerprint();
        var replay=Open();
        journal.Restore(replay,CancellationToken.None);
        BlastShot release=null;
        sim.BlastStarted+=shot=>{if (shot.Owner==Tribe.Blue) release=shot;};
        Advance(sim,355); Advance(replay,355);
        Check(release!=null && Math.Abs(release.StartTurn-252)<=4 && Math.Abs(release.TargetX-31)<0.002f && Math.Abs(release.TargetZ-45)<0.002f &&
            !sim.ApproachingSpell && !sim.Shaman.HasDestination && sim.SpellShots(2)==0,
            $"paid cast at {release?.StartTurn} toward ({release?.TargetX},{release?.TargetZ}), pending={sim.ApproachingSpell}, walking={sim.Shaman.HasDestination}, shots={sim.SpellShots(2)}, shaman=({sim.Shaman.X:F2},{sim.Shaman.Z:F2})");
        Check(replay.InfernoStateFingerprint()==sim.InfernoStateFingerprint() && journal.CommandCount==1,"saved approach replayed an extra cast");
        Console.WriteLine($"Inferno paid approach: original cast turn 252; remake turn {release.StartTurn}, from ({release.SourceX:F2},{release.SourceZ:F2}), stock 1 to 0, resumed from 207.");

        var manual=Open(); Advance(manual,182);
        Check(manual.Orders.ApproachSpell(2,31,45,false),"manual approach rejected");
        Advance(manual,355);
        Check(!manual.ApproachingSpell && manual.SpellShots(2)==1 && manual.Shaman.Z==sim.Shaman.Z &&
            manual.Orders.CastSpell(2,31,45),"walk-only mode failed to hold the aimed shot");

        var bank=Open(); Advance(bank,182);
        Check(bank.Orders.ApproachSpell(2,18,30,true),"coast target blocked");
        BlastShot coast=null;
        bank.BlastStarted+=shot=>{if (shot.Owner==Tribe.Blue) coast=shot;};
        Advance(bank,380);
        Check(coast!=null && Math.Abs(coast.TargetX-18)<0.002f && Math.Abs(coast.TargetZ-30)<0.002f && bank.SpellShots(2)==0,"unable to cast over shore");
        Console.WriteLine($"Inferno shore shot: turn {coast.StartTurn} from ({coast.SourceX:F2},{coast.SourceZ:F2}) to water (18,30).");

        // At (36,23) a normal shaman step finishes too early. The reachable
        // quarter of coastal cell (38,40) is dry but its centre is underwater.
        foreach (var target in new[]{(x:36f,z:18.5f),(x:42.5f,z:41.5f),(x:39.5f,z:44.5f)})
        {
            var edge=Open();
            var log=edge.Orders.Journal=new InfernoJournal(Seed,false,new string('A',64));
            Advance(edge,182);
            Check(edge.Orders.ApproachSpell(2,target.x,target.z,true) && edge.Shaman.FinishCastingStep,"edge approach rejected");
            Advance(edge,230);
            log.SavedTurn=edge.TickNumber;
            log.SavedState=edge.InfernoStateFingerprint();
            var restored=Open();
            log.Restore(restored,CancellationToken.None);
            int attempts=0;
            edge.BlastStarted+=shot=>
            {
                if (shot.Owner!=Tribe.Blue) return;
                attempts++;
                Check(Math.Abs(shot.TargetX-target.x)<0.002f && Math.Abs(shot.TargetZ-target.z)<0.002f,
                    "the shore move changed the cursor aim");
            };
            Advance(edge,362); Advance(restored,362);
            Check(attempts==1 && edge.SpellShots(2)==0 && edge.Shaman.IsAlive && !edge.Shaman.IsDrowning &&
                !edge.ApproachingSpell && !edge.Shaman.FinishCastingStep && !edge.Shaman.IsMoving &&
                restored.InfernoStateFingerprint()==edge.InfernoStateFingerprint() && log.CommandCount==1,
                $"edge cast to {target} failed or replay diverged");
        }
        var held=Open(); Advance(held,182);
        Check(held.Orders.ApproachSpell(2,36,18.5f,false),"manual edge order");
        Advance(held,306);
        Check(!held.ApproachingSpell && held.SpellShots(2)==1 && held.Orders.CastSpell(2,36,18.5f),"manual edge shot");
        var interrupted=Open(); Advance(interrupted,182);
        Check(interrupted.Orders.ApproachSpell(2,36,18.5f,true) && interrupted.Orders.OrderMove(interrupted.Shaman,31,30)
            && !interrupted.Shaman.FinishCastingStep && !interrupted.ApproachingSpell,"edge order survived a new walk");
        Console.WriteLine("Exact shoreline casts passed paid, held, replaced and restored orders.");

        var blocked=Open(); Advance(blocked,182);
        Check(blocked.Orders.ApproachSpell(2,89,88,true),"distant island target rejected");
        Advance(blocked,400);
        Check(blocked.ApproachingSpell && blocked.SpellShots(2)==1 && blocked.Orders.OrderStop(blocked.Shaman) &&
            !blocked.ApproachingSpell,"unreachable target spent mana or ignored Stop");
        Advance(blocked,430);
        Check(blocked.Orders.ApproachSpell(2,89,88,true) && blocked.Orders.OrderMove(blocked.Shaman,31,30) &&
            !blocked.ApproachingSpell,"ordinary ground order did not replace a pending cast");
    }
}
