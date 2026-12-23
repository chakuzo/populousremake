using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Rush()
    {
        var (sim,_)=World(new ShoreRules(Roster(8,8)));
        sim.SetViewer(Tribe.Ivory);
        for(int i=0;i<100;i++)sim.Tick();
        void Kill(Tribe victim)
        {
            var p=sim.LeaderOf(victim);
            sim.DamagePerson(p,p.Life,attacker:Tribe.Ivory);
            sim.Tick();
        }
        int Bolt()=>sim.SpellShots(3)*80000+sim.SpellChargeBalance(3).mana;
        int Award()=>sim.PendingShamanMana.remaining;
        sim.Orders.SetAllSpellCharging(false,false);
        Kill(Tribe.Teal);
        int reward=Award();
        Check(reward==40000 && sim.ShamanRushRemaining==36,"unexpected early kill boost");
        for(int i=0;i<160;i++)sim.Tick();
        Check(Award()==reward && sim.LastShamanManaUse<0,"lost the award while all switches were off");
        Check(sim.Orders.SetSpellCharging(3,true),"arm Lightning to receive mana");
        int fired=sim.TickNumber,paid=0,earned=0,initial=Bolt();
        const int secondsAtNormal=16;
        for(int i=0;i<secondsAtNormal*ShoreRules.NormalTurnsPerSecond;i++)
        {
            int prior=Award();
            sim.Tick();
            bool pulse=sim.TickNumber%4==0;
            if(pulse)
            {
                earned+=sim.SpellChargeRate().spellBudget;
                paid++;
                Check(Award()<prior && sim.LastShamanManaUse==sim.TickNumber,"missed a payment");
            }
            else Check(Award()==prior,"payment outside the income cycle");
        }
        Check(Award()==0 && paid==36 && sim.ShamanRushRemaining==0 && Bolt()-initial==earned+reward,
            $"payment mismatch {Bolt()-initial}, {earned} earned, {reward} bonus");
        Kill(Tribe.Dakini);
        for(int i=0;i<44;i++)sim.Tick();
        int rest=Award();
        Kill(Tribe.Matak);
        Check(Award()==rest+reward,"a repeat kill lost the earlier balance");
        for(int i=0;i<4;i++)sim.Tick();
        Check(Award()<rest+reward && sim.ShamanRushRemaining==35,"a repeat kill delayed the bonus");
        Console.WriteLine($"After idle until turn {fired}, {paid} payments in {secondsAtNormal} seconds at Normal, {reward} extra to Lightning. Repeat kill kept {rest}.");
    }

    private static void Events()
    {
        Rush();
        var seats=Roster(8,8);
        seats[3]=seats[3].With(team:2);
        seats[7]=seats[7].With(team:2);
        var (sim,_)=World(new ShoreRules(seats));
        sim.SetViewer(Tribe.Ivory);
        var seen=new List<IslandReport>();
        sim.Report+=seen.Add;
        for(int i=0;i<100;i++)sim.Tick();
        var p=sim.LeaderOf(Tribe.Teal);
        sim.DamagePerson(p,p.Life,attacker:Tribe.Ivory);
        sim.Tick();
        var first=seen.Single();
        Check(first.Kind==IslandEvent.Shaman && first.Owner==Tribe.Teal && first.Victor==Tribe.Ivory &&
            first.X==p.X && first.Z==p.Z && first.Turn==sim.TickNumber && first.Mana>0 &&
            sim.PendingShamanMana.remaining==first.Mana,"event did not use the awarded balance");
        foreach(var victim in new[]{Tribe.Matak,Tribe.Ember})
        {
            var unit=sim.LeaderOf(victim);
            sim.DamagePerson(unit,unit.Life,attacker:victim==Tribe.Matak?Tribe.Ivory:null);
            sim.Tick();
            Check(seen.Last().Owner==victim && seen.Last().Victor==null && seen.Last().Mana==0,
                "unearned Shaman credit "+victim);
        }
        Check(sim.Surrender(Tribe.Violet),"surrender for defeat report");
        for(int t=0;t<24;t++)sim.Tick();
        Check(seen.Count==4 && seen.Last().Kind==IslandEvent.Defeat && seen.Last().Owner==Tribe.Violet,
            "surrender duplicates");
        Console.WriteLine($"Shaman event, Teal to Ivory, {first.Mana} mana pending. Ally, accident and surrender handled.");
    }
}
