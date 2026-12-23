using System;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class InfernoLateRaidChecks
{
    internal static void Run(string level)
    {
        CheckBranch(false);
        CheckBranch(true);
        void CheckBranch(bool occupyMarker)
        {
            var plans=InfernoOpening.Load(Path.GetDirectoryName(level));
            var sim=InfernoChecks.LoadMatch(level,out _,plans);
            var red=plans[0];
            var marker=red.Marker(15);
            SimUnit observer=null;
            SimUnit[] priests=Array.Empty<SimUnit>();
            DakiniWarParty wave=null;
            int cast=-1,stepOff=-1,peakCloaked=0,reached=-1,engaged=-1;
            SimUnit[] followers=Array.Empty<SimUnit>();
            int hold=-1,reset=-1,restart=-1,repeatedRaid=-1;
            sim.EnchantmentStarted+=spell=>
            {
                if (wave!=null && spell.Owner==Tribe.Dakini && spell.Model==6 && cast<0) cast=sim.TickNumber;
            };
            while (!sim.SkirmishEnded && sim.TickNumber<14500)
            {
                sim.Tick();
                int turn=sim.TickNumber;
                if (turn==16) red.AttackStage=(DakiniAttackStage)99;
                if (turn==7800)
                {
                    red.AttackStage=DakiniAttackStage.MarkerOrPreachers;
                    var house=InfernoChecks.PlantTarget(sim,Tribe.Blue,7,31,35);
                    Require(house!=null,"could not place the comparison Warrior school");
                    house.Construction.Wood=house.Construction.RequiredWood;
                    house.Construction.Stage=4;
                    observer=sim.AddSettlementBrave(Tribe.Blue,82,118);
                }
                // Native holds six Braves inside marker 15 until the CP scan on turn 8128.
                if (occupyMarker && turn==8127)
                {
                    for (int i=0;i<6;i++) sim.AddSettlementBrave(Tribe.Blue,marker.x+i%2,marker.z+i/2%2);
                    // Three Warriors, three Preachers and four Firewarriors fill ten
                    // positions. Supply the two free Braves for the full-size marker control.
                    for (int i=0;i<2;i++) sim.AddSettlementBrave(Tribe.Dakini,33+i,124);
                }
                if (observer!=null)
                {
                    observer.X=82; observer.Z=118;
                    observer.IsInvisible=true;
                    observer.SetLife(12000);
                }
                if (turn==8128)
                {
                    hold=red.AttackStage==DakiniAttackStage.Hold ? turn : -1;
                    wave=red.AssaultColumn;
                    Console.WriteLine($"Turn {turn}, marker count configured {occupyMarker}, stage {red.AttackStage}, members {wave?.Members.Count}, priest count {wave?.Members.Count(p=>p.Role==UnitRole.Preacher)}, objective {wave?.Marker}, school {wave?.School?.Model}.");
                    Require(wave!=null && hold==turn,"stage three deferred despite the measured prerequisites");
                    followers=wave.Members.Where(p=>p.Role!=UnitRole.Shaman).ToArray();
                    if (occupyMarker)
                        Require(wave.Marker==marker && wave.Members.Count==13 && wave.Spells.SequenceEqual(new[]{4,3,4}),"12-person marker raid has the wrong target or attack spells");
                    else
                    {
                        priests=wave.Members.Where(p=>p.Role==UnitRole.Preacher).ToArray();
                        Require(wave.School?.Model==7 && wave.CloakAtHome && priests.Length==5,"five Preachers did not receive the Warrior school raid");
                    }
                }
                if (turn>8128 && wave!=null && !occupyMarker)
                {
                    if (cast>=0) peakCloaked=Math.Max(peakCloaked,priests.Count(p=>p.IsInvisible));
                    if (wave.CloakTurn>=0 && stepOff<0 && !wave.HomeMuster) stepOff=turn;
                }
                if (turn>8128 && wave!=null)
                {
                    if (reached<0 && followers.Any(p=>sim.InsideScriptMarker(occupyMarker ? marker : (31,35),8,p.X,p.Z))) reached=turn;
                    if (engaged<0 && followers.Any(p=>p.HasAttackOrder || p.InCombat || p.ListeningTo!=null)) engaged=turn;
                }
                if (turn==10176 && red.AttackStage==DakiniAttackStage.Reset) reset=turn;
                if (turn==12224 && red.AttackStage==DakiniAttackStage.School) restart=turn;
                if (turn==14272 && red.AttackStage==DakiniAttackStage.Ambush) repeatedRaid=turn;
            }
            Console.WriteLine($"Marker {occupyMarker}, priest Invisibility {cast}, cloaked priests {peakCloaked}, departure {stepOff}, arrival {reached}, contact {engaged}, reset {reset}, restart {restart}, new school raid {repeatedRaid}.");
            Require(reset==10176 && restart==12224,"CP did not return to stage zero");
            if (!occupyMarker)
                Require(cast>8128 && peakCloaked>0 && stepOff==cast+20 && reached>stepOff,
                    "Preachers missed the cloak, 20-turn departure or approach to Blue");
        }
    }

    private static void Require(bool value,string detail)
    {
        if (!value) throw new InvalidOperationException(detail);
    }
}
