using System;
using System.Linq;
using PopulousRemake;

internal static class RetrainingChecks
{
    private static readonly UnitRole[] Followers =
        { UnitRole.Brave, UnitRole.Warrior, UnitRole.Preacher, UnitRole.Spy, UnitRole.Firewarrior };

    private static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("School admission: "+message);
    }

    private static void Until(IslandSimulation sim,Func<bool> ready,int turns,string message)
    {
        int end=sim.TickNumber+turns;
        while (!ready() && sim.TickNumber<end) sim.Tick();
        Check(ready(),message);
    }

    internal static void Run()
    {
        foreach (int model in new[]{5,6,7,8}) CheckSchool(model);
        Console.WriteLine("All four schools retrained the four other follower roles. A matching specialist and the Shaman sheltered without tuition, made room for a pupil and resumed their orders.");
    }

    private static void CheckSpellPupils(IslandSimulation sim,DwellingSite school)
    {
        Check(sim.Orders.ReleaseSettlementOccupant(school,sim.Shaman),"release before casting");
        var hut=school.Construction;
        int x=school.X+7,z=school.Z+2;
        var donor=sim.AddSettlementBrave(Tribe.Blue,x,z);
        sim.GrantHeadShot(9);
        Check(sim.CastSummon(9,x,z),"Ghost Army cast");
        Until(sim,()=>sim.Braves.Any(p=>p.IsGhost),60,"ghost summon");
        var ghost=sim.Braves.First(p=>p.IsGhost);
        int slot=Array.IndexOf(sim.Braves.ToArray(),ghost);
        int people=sim.TribePopulation(Tribe.Blue);
        Check(sim.Orders.OrderEnterDwelling(ghost,school),"ghost pupil rejected");
        Until(sim,()=>hut.Trainee==ghost,180,"ghost outside");
        Check(sim.SpellChargeRate().perPupil==0 && hut.TrainingMana==0,"tuition assigned to apparition");
        sim.Tick();
        var spirit=sim.Braves[slot];
        Check(spirit.IsGhost && spirit.Role==UnitRole.Warrior && !ghost.IsAlive &&
            sim.TribePopulation(Tribe.Blue)==people,"ghost training took more than one turn or created a real follower");
        int life=spirit.Life;
        sim.DamagePerson(spirit,1);
        Check(spirit.Life==life-1,"trained apparition lost more than one life to a one-point injury");
        sim.DamagePerson(spirit,spirit.Life);
        Check(!spirit.IsAlive && sim.TribePopulation(Tribe.Blue)==people,"trained apparition survived fatal damage");

        var subject=sim.AddSettlementBrave(Tribe.Dakini,x,z+1);
        sim.GrantHeadShot(7);
        Check(sim.CastHypnotism(x,z+1),"Hypnotism cast");
        Until(sim,()=>sim.Braves.Any(p=>p.IsAlive && sim.IsHypnotised(p)),70,"temporary Blue pupil");
        var hypnotised=sim.Braves.Single(p=>p.IsAlive && sim.IsHypnotised(p));
        slot=Array.IndexOf(sim.Braves.ToArray(),hypnotised);
        Check(!subject.IsAlive && sim.Orders.OrderEnterDwelling(hypnotised,school),"hypnotised order");
        Until(sim,()=>sim.Braves[slot]!=hypnotised,425,"pupil did not graduate before expiry");
        var warrior=sim.Braves[slot];
        Check(warrior.Role==UnitRole.Warrior && sim.IsHypnotised(warrior),"graduation lost hypnosis");
        Until(sim,()=>!warrior.IsAlive,440,"permanent Blue graduate from a temporary convert");
        Check(sim.Enemies.Any(p=>p.IsAlive && p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior),
            "graduate failed to return to Dakini as Warrior");
        Check(sim.Orders.OrderEnterDwelling(sim.Shaman,school),"Shaman order after spells");
        Until(sim,()=>sim.Shaman.Sheltered,130,"Shaman did not resume shelter");
    }

    private static void CheckSchool(int model)
    {
        var field=new Program.Field(64);
        for (int z=0;z<64;z++)
        for (int x=0;x<64;x++) field.SetHeight(x,z,192);
        var villagers=Enumerable.Range(0,7).Select(i=>(9f+i%3,11f+i/3)).ToArray();
        var rivals=Followers.Select((role,i)=>(Tribe.Dakini,role,38+i,43)).ToList();
        rivals.Add((Tribe.Dakini,UnitRole.Shaman,46,45));
        var sim=IslandSimulation.CreateFourTribeMatch(field,10,10,villagers,rivals,4752);
        var visitors=sim.Enemies.Where(p=>p.Role!=UnitRole.Shaman).ToArray()
            .Select(p=>sim.ChangeFollowerTribe(p,Tribe.Blue)).ToArray();
        var school=sim.PlaceSettlementPlan(Tribe.Blue,model,16,12);
        var hut=school.Construction;
        sim.AddLooseTimber(13,12,800);
        foreach (var brave in sim.Braves.Take(villagers.Length)) Check(sim.Orders.OrderBuild(brave,school),"builders");
        Until(sim,()=>school.Complete,1400,"school did not open");
        var local=visitors.Single(p=>p.Role==school.TrainingRole);
        foreach (var visitor in visitors)
        {
            visitor.X=hut.ApproachX;
            visitor.Z=hut.ApproachZ;
            visitor.Life=150;
        }
        Check(sim.Orders.OrderEnterDwelling(local,school),"own profession rejected");
        Until(sim,()=>local.Sheltered,120,"specialist did not enter");
        Check(sim.Orders.SendToNearestSettlement(sim.Shaman,model)==school,"nearest school order for Shaman");
        for (int i=0;i<150;i++) sim.Tick();
        Check(local.Sheltered && hut.Trainee==null && hut.TrainingMana==0 &&
            sim.SpellChargeRate().perPupil==0 && !sim.Shaman.IsInsideHut,"lodger charged mana or second lodger entered");
        Check(sim.Orders.ReleaseSettlementOccupant(school,local),"release specialist");
        Until(sim,()=>sim.Shaman.Sheltered,160,"waiting Shaman did not enter");
        foreach (var previous in visitors.Where(p=>p!=local))
        {
            int slot=Array.IndexOf(sim.Braves.ToArray(),previous);
            Check(sim.Orders.OrderEnterDwelling(previous,school),"pupil rejected "+previous.Role);
            Until(sim,()=>hut.Trainee==previous,160,"pupil did not displace Shaman");
            Check(!sim.Shaman.IsInsideHut && sim.Shaman.HutOrder==hut && school.ResidentCount==0,"displaced order lost");
            Until(sim,()=>hut.TrainingMana==school.TrainingCost,900,"mana never reached tuition");
            sim.Tick();
            var graduate=sim.Braves[slot];
            Check(!previous.IsAlive && graduate!=previous && graduate.Role==school.TrainingRole &&
                graduate.MaxLife==graduate.Life && graduate.Life>150 && hut.TrainingMana==0 &&
                !sim.Orders.OrderEnterDwelling(previous,school),"replacement, health or stale input");
            Until(sim,()=>sim.Shaman.Sheltered,160,"Shaman did not return after graduation");
        }
        if (model==7) CheckSpellPupils(sim,school);
        Check(sim.Orders.SetSettlementDismantle(school,true) && !sim.Shaman.IsInsideHut && sim.Shaman.HutOrder==null,
            "dismantling left the Shaman inside");
    }
}
