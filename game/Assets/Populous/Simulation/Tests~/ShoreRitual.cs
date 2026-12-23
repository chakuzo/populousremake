using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void MeasurePrayer(WorshipSite site,int people,int seconds)
    {
        var (sim,_)=World(new ShoreRules(Roster(2,2)));
        for(int i=0;i<80;i++)sim.Tick();
        var head=sim.StoneAt(site);
        Check(head.RequiredWorshippers==3 && head.PrayerSeats==6,"competitive prayer seats");
        for(int i=0;i<people;i++)
        {
            var person=sim.MyPeople[i];
            person.X=head.X;person.Z=head.Z-1;
            Check(sim.Orders.OrderWorship(person,site),"seat "+i);
        }
        if(people==6)Check(!sim.Orders.OrderWorship(sim.MyPeople[6],site),"a seventh voice joined");
        int first=-1,initial=0;
        int expected=seconds*ShoreRules.NormalTurnsPerSecond;
        for(int turn=0;turn<expected+160 && !head.Depleted;turn++)
        {
            sim.Tick();
            if(first<0 && head.Worshippers==people && head.Progress>0)
            {
                first=sim.TickNumber;
                initial=head.Progress;
                foreach(var p in sim.MyPeople.Take(people))
                {
                    float x=p.X-head.X,z=p.Z-head.Z;
                    Check(x*x+z*z>=3.9f && p.FacingX*x+p.FacingZ*z<-1.95f,"kneel facing the totem");
                    foreach(var q in sim.MyPeople.Take(people))
                        Check(p==q || (p.X-q.X)*(p.X-q.X)+(p.Z-q.Z)*(p.Z-q.Z)>1,"overlapping prayer seats");
                }
            }
        }
        int duration=sim.TickNumber-first+initial*4/people;
        Check(first>0 && head.Depleted && Math.Abs(duration-expected)<=1,$"{people} at {site} took {duration} turns");
        Console.WriteLine($"{site} at {people} voices, {duration} turns ({seconds} seconds).");
    }

    private static void RenewTotems()
    {
        var (sim,_)=World(new ShoreRules(Roster(2,2)));
        int rewards=0;
        sim.ShrineClaimed+=(tribe,id)=>rewards++;
        var shrine=sim.VolcanoHead;
        void Party(Tribe seat)
        {
            sim.SetViewer(seat);
            foreach(var p in sim.MyPeople.Take(6))
            {
                (p.X,p.Z)=(shrine.X,shrine.Z-1);
                Check(sim.Orders.OrderWorship(p,WorshipSite.Volcano),"fresh petition");
            }
            for(int t=0;t<1200 && shrine.ReturnTurn<0;t++)sim.Tick();
            Check(sim.HeadShots(16)==1 && shrine.Depleted && shrine.ReturnTurn-sim.TickNumber==4320,
                "renewal countdown");
        }
        for(int i=0;i<90;i++)sim.Tick();
        Party(Tribe.Blue);
        int wake=shrine.ReturnTurn;
        for(int i=0;i<220;i++)sim.Tick();
        Check(shrine.Removed && !sim.AngelHead.Depleted && !sim.Orders.OrderWorship(sim.MyPeople[0],WorshipSite.Volcano),
            "submerged totem accepted a new order");
        var home=sim.Shores.Map.Camp(0);
        foreach(var p in sim.MyPeople.Take(6))(p.X,p.Z)=home;
        while(sim.TickNumber<wake-20)sim.Tick();
        Check(shrine.Depleted && shrine.SinkDepth>0 && shrine.SinkDepth<600 && rewards==1,"return pose");
        while(sim.TickNumber<wake)sim.Tick();
        Check(!shrine.Depleted && shrine.ReturnTurn<0 && shrine.SinkDepth==0 && !shrine.RewardPending &&
            shrine.Worshippers==0 && shrine.Progress==0 && !shrine.Contested &&
            shrine.PrayerLeader==Tribe.Neutral && sim.Claimed(Tribe.Blue,16),"head did not reset or lost a charge");
        Check(!sim.Orders.OrderWorship(sim.MyPeople[0],WorshipSite.Volcano),"duplicate stockpile");
        Party(Tribe.Dakini);
        Check(rewards==2 && sim.Claimed(Tribe.Dakini,16) && sim.Claimed(Tribe.Blue,16),"new winner took original prize");
        Check(sim.SpendSpellShot(16) && !sim.SpendSpellShot(16),"second tribe charge");
        sim.SetViewer(Tribe.Blue);
        Check(sim.SpendSpellShot(16) && !sim.SpendSpellShot(16),"first tribe charge");
        Console.WriteLine($"Volcano returned at {wake}. Two tribes spent one gift each, no shared stock or free repeat.");
    }

    private static void Ritual()
    {
        MeasurePrayer(WorshipSite.Angel,6,180);
        MeasurePrayer(WorshipSite.Angel,3,360);
        MeasurePrayer(WorshipSite.Volcano,6,120);
        MeasurePrayer(WorshipSite.Volcano,3,240);
        foreach(bool allied in new[]{true,false})
        {
            var seats=Roster(2,2);
            if(allied)
            {
                seats=Roster(3,3);
                seats[0]=seats[0].With(team:1);
                seats[1]=seats[1].With(team:1);
            }
            var (sim,_)=World(new ShoreRules(seats));
            for(int i=0;i<80;i++)sim.Tick();
            var head=sim.AngelHead;
            SimUnit[] Pray(Tribe tribe,int count,float side)
            {
                sim.SetViewer(tribe);
                var people=sim.MyPeople.Take(count).ToArray();
                for(int i=0;i<count;i++)
                {
                    var p=people[i];
                    p.X=head.X+side;p.Z=head.Z+i*.34f;
                    Check(sim.Orders.OrderWorship(p,WorshipSite.Angel),"contest, order "+tribe);
                }
                return people;
            }
            var first=Pray(Tribe.Blue,allied?1:5,-1f);
            var second=Pray(Tribe.Dakini,allied?2:3,1f);
            var crowd=first.Concat(second).ToArray();
            var roster=new System.Collections.Generic.List<SimUnit>();
            bool checkedTeam=false;
            int fighting=0,praying=0,paired=0;
            for(int t=0;t<5100 && !head.Depleted;t++)
            {
                sim.Tick();
                int fighters=crowd.Count(p=>p.HasAttackOrder || p.InCombat);
                fighting=Math.Max(fighting,fighters);
                paired=Math.Max(paired,crowd.Count(p=>p.InCombat));
                praying=Math.Max(praying,head.Worshippers);
                if(allied && !checkedTeam && head.Worshippers==3)
                {
                    foreach(var tribe in new[]{Tribe.Blue,Tribe.Dakini,Tribe.Chumara})
                    {
                        sim.SetViewer(tribe);
                        head.GetPrayerSide(roster,sim);
                        Check(tribe==Tribe.Chumara ? roster.Count==0 :
                            roster.Count==3 && roster[0].Tribe==tribe && crowd.All(roster.Contains),
                            "allied prayer count and local selection "+tribe);
                    }
                    sim.SetViewer(Tribe.Dakini);
                    checkedTeam=true;
                }
                if(!allied && first.Any(p=>p.IsAlive) && second.Any(p=>p.IsAlive))
                    Check(head.Progress==0,"rival tribes prayed through a battle");
            }
            for(int t=0;t<20;t++)sim.Tick();
            Console.WriteLine($"{(allied?"Allied":"Rival")} ritual, {fighting} responding, {paired} in contact, {praying} praying, {head.RewardOwner} at {sim.TickNumber}.");
            if(allied)
            {
                Check(checkedTeam && fighting==0 && praying==3 && head.Depleted && sim.Claimed(Tribe.Dakini,13) &&
                    !sim.Claimed(Tribe.Blue,13),"combined worship deserves one reward");
            }
            else
            {
                Check(fighting>=7 && paired>=3,"crowd ignored an attack");
                Check(!first.Any(p=>p.IsAlive) || !second.Any(p=>p.IsAlive),"unresolved totem fight");
                int alive=crowd.Count(p=>p.IsAlive);
                Check(praying==alive && (alive<3 || head.Depleted),"survivors did not resume prayer, "+alive);
            }
        }
    }
}
