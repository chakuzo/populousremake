using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    // A separate field trial from the isolated odds check in Visitors.
    // Walk from one starting camp to the next under normal orders.
    // A missed roll still leaves witnesses at the door during sabotage.
    private static void Infiltrations(string[] args)
    {
        int i=Array.IndexOf(args,"infiltrations");
        int count=i>=0 && i+1<args.Length?int.Parse(args[i+1]):1;
        int only=i>=0 && i+2<args.Length?int.Parse(args[i+2]):0;
        int[] targets={1,4,5,6,7,8};
        if(count<1 || count>2000 || only!=0 && !targets.Contains(only))
            throw new ArgumentException("infiltrations [1..2000 seeds] [1,4,5,6,7,8 or 0 for all targets]");
        if(i>=0)Console.WriteLine("level,seed,target,checks,first,last,challenge,unmasked,reached,torch,sermon");
        foreach(int model in targets)
        {
            if(only!=0 && only!=model)continue;
            foreach(var level in new[]{ShorePlayer.Easy,ShorePlayer.Medium,ShorePlayer.Hard,ShorePlayer.Brutal})
            for(int j=0;j<count;j++)
            {
                const int limit=4000;
                int seed=710011+j;
                var map=new ShoreMap(ShoreLayout.Crown,ShoreScale.Compact,8,true);
                var (sim,_)=World(new ShoreRules(Roster(2),seed,training:true,map:map));
                sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
                var spy=sim.MyPeople.First(p=>p.Role==UnitRole.Spy);
                var modelToCopy=sim.Enemies.First(p=>p.Role==UnitRole.Warrior);
                var roof=sim.Dwellings.First(s=>s.Tribe==Tribe.Dakini && (model==1?s.IsHouse:s.Model==model)).Walls;
                int first=0,last=0,checks=0,challenge=0,unmasked=0,arrival=0,torch=0,sermon=0;
                sim.SpyInspected+=(tribe,success)=>
                {
                    if(tribe!=Tribe.Dakini)return;
                    // Decisions happen just before the tick counter advances.
                    int now=sim.TickNumber+1;
                    Check(last==0 || now-last>6*IslandSimulation.TicksPerSecond,"duplicate roll during a visit");
                    if(first==0)first=now;
                    last=now;
                    checks++;
                    if(success)challenge=now;
                    Check(level!=ShorePlayer.Brutal || success,"Brutal refused an eligible challenge");
                };
                sim.SpyLitFire+=p=>{if(p==spy)torch=sim.TickNumber;};

                Check(sim.Orders.OrderAttack(spy,modelToCopy),"copy a rival Warrior");
                for(int t=0;t<24;t++)sim.Tick();
                Check(spy.IsDisguised && sim.Orders.OrderSabotage(spy,roof),"order a disguised approach");
                Check(sim.SetSteward(Tribe.Dakini,level),"assign defending computer");
                for(int t=0;t<limit && spy.IsAlive && !sim.SkirmishEnded;t++)
                {
                    sim.Tick();
                    if(arrival==0 && spy.SabotageArrival>=0)arrival=sim.TickNumber;
                    if(unmasked==0 && !spy.IsDisguised)unmasked=sim.TickNumber;
                    if(challenge==sim.TickNumber && sim.Enemies.Any(p=>p.SermonTarget==spy))sermon=challenge;
                    if(torch>0 || spy.SabotageTarget==null)break;
                }
                if(i>=0)Console.WriteLine($"{level},{seed},{model},{checks},{first},{last},{challenge},{unmasked},{arrival},{torch},{sermon}");
            }
        }
        if(i<0)Console.WriteLine("Disguised approaches to six buildings completed at all four levels.");
    }
}
