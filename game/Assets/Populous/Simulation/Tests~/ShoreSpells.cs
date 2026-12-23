using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Casts()
    {
        int played=0;
        foreach(int model in Enumerable.Range(2,20))
        {
            var (sim,field)=World(new ShoreRules(Roster(8,8)));
            for(int i=0;i<8;i++)
            {
                var tribe=(Tribe)i;
                sim.SetViewer(tribe);
                sim.Orders.SetAllSpellCharging(false,false);
                sim.GrantHeadShot(model);
                if(ShoreRules.BonusOnly(model))
                {
                    Check(sim.SpellCapacity(model)==0 && sim.SpellShots(model)==0 &&
                        !sim.Orders.CastSpell(model,sim.Leader.X,sim.Leader.Z),"special "+model);
                    continue;
                }
                int distance=Math.Min(7,(int)sim.PlayerSpellRange(model));
                var target=ShoreMap.Classic.Camp(sim.Shores[i].Start,0,distance);
                float x=target.x,z=target.z;
                Check(!sim.IsShamanCasting && sim.SpellShots(model)==1,"other player already casting "+model);
                Check(sim.Orders.CastSpell(model,x,z),$"seat {i} blocked {model} target {sim.CheckPlayerSpellTarget(model,x,z)}");
                Check(sim.IsShamanCasting && !sim.Orders.CastSpell(model,x,z) &&
                    !sim.Orders.OrderMove(sim.MyShaman,target.x,target.z),"concurrent cast "+model);
                played++;
            }
            for(int i=0;i<260;i++)sim.Tick();
            for(int i=0;i<8;i++)
            {
                sim.SetViewer((Tribe)i);
                Check(!sim.IsShamanCasting && sim.SpellShots(model)==0 && sim.HeadShots(model)==0,
                    $"seat {i} never spent shot {model}");
            }
        }
        Check(played==8*17,"spell inventory");
        var (walk,terrain)=World(new ShoreRules(Roster(8,8)));
        for(int i=0;i<8;i++)
        {
            walk.SetViewer((Tribe)i);
            walk.Orders.SetAllSpellCharging(false,false);
            walk.GrantHeadShot(2);
            var target=ShoreMap.Classic.Camp(walk.Shores[i].Start,4,13);
            Check(walk.Orders.ApproachSpell(2,target.x,target.z,true),"approach "+i);
        }
        for(int i=0;i<320;i++)walk.Tick();
        for(int i=0;i<8;i++)
        {
            walk.SetViewer((Tribe)i);
            Check(!walk.ApproachingSpell && walk.BlastCharges==0,"auto-cast "+i);
        }
        Console.WriteLine($"{played} casts. All eight Shamans can cast together, including auto-approach.");
    }

    private static void Rites()
    {
        var (sim,field)=World(new ShoreRules(Roster(8,8)));
        int rewards=0;
        sim.ShrineClaimed+=(tribe,model)=>rewards++;
        void Send(Tribe seat,WorshipSite site,int first,int number)
        {
            sim.SetViewer(seat);
            for(int i=first;i<first+number;i++)
                Check(sim.Orders.OrderWorship(sim.MyPeople[i],site),"prayer refused");
        }
        Send(Tribe.Ivory,WorshipSite.Angel,0,2);
        Send(Tribe.Teal,WorshipSite.Volcano,0,3);
        for(int i=0;i<3700 && rewards==0;i++)sim.Tick();
        Check(sim.AngelHead.Attending(Tribe.Ivory)==2 && sim.AngelHead.Progress==0 &&
            sim.Claimed(Tribe.Teal,16) && sim.SpellShots(16)==1,"threshold or missing Volcano "+rewards);
        Send(Tribe.Ivory,WorshipSite.Angel,2,1);
        for(int i=0;i<5200 && rewards==1;i++)sim.Tick();
        Check(sim.Claimed(Tribe.Ivory,13) && sim.SpellShots(13)==1,"missing Angel");
        for(int i=0;i<8;i++)
        {
            sim.SetViewer((Tribe)i);
            Check(sim.HeadShots(13)==(i==7?1:0) && sim.HeadShots(16)==(i==6?1:0),"wrong reward");
            Check(!sim.Orders.OrderWorship(sim.MyPeople[6],WorshipSite.Angel),"second prayer");
            Check(sim.Orders.SetAllSpellCharging(true,true),"focus all");
            if(i==7 || i==6)Check(sim.SpendSpellShot(i==7?13:16),"reward lost");
        }
        for(int i=0;i<500;i++)sim.Tick();
        for(int i=0;i<8;i++)
        {
            sim.SetViewer((Tribe)i);
            Check(sim.SpellShots(13)==0 && sim.SpellShots(16)==0 && sim.SpellRecharge(13)==0 &&
                sim.SpellRecharge(16)==0 && rewards==2,"recharged one-shot");
        }
        Console.WriteLine("Two journeys, three-person threshold, individual one-use rewards on seats seven and eight.");
    }
}
