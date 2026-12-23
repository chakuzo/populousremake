using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PopulousRemake;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal IReadOnlyList<SimUnit> TrialPeople(Tribe tribe) => households[(int)tribe].Followers;
    }
}

internal static partial class ShoreChecks
{
    // Self-play runs the shipping simulation. Seat zero is a human slot
    // handed to the same AI controller as a disconnected player.
    private sealed class Result : ShoreObservation
    {
        public string Level;
        public int Camp,Team,Place,Lost,FirstRaid,Raids,Peak;
        public bool Won;
        public int FirstWatch,WatchTurns;
        public List<object> Samples=new();
    }

    private static void Trials(string[] args)
    {
        string[] options=args.Skip(Array.IndexOf(args,"trial")+1).ToArray();
        if(options.Length==1 && options[0]=="batch")
        {
            string line;
            while((line=Console.ReadLine())!=null)
                if(!string.IsNullOrWhiteSpace(line))Trial(line.Split(' ',StringSplitOptions.RemoveEmptyEntries));
        }
        else Trial(options);
    }

    private static void Trial(string[] options)
    {
        if(options.Length is <8 or >11)
            throw new ArgumentException("trial <seed> <layout> <scale> <capacity> <totems 0|1> <rotation> <turns> <comma-separated levels> [sample interval or 0] [team digits] [opening offset]");
        int seed=int.Parse(options[0]),rotation=int.Parse(options[5]),limit=int.Parse(options[6]);
        int interval=options.Length>=9 ? int.Parse(options[8]) : 0;
        var map=new ShoreMap(Enum.Parse<ShoreLayout>(options[1],true),Enum.Parse<ShoreScale>(options[2],true),
            int.Parse(options[3]),options[4] switch { "0"=>false,"1"=>true,_=>throw new ArgumentException("totems") });
        if(!Enum.IsDefined(map.Layout) || !Enum.IsDefined(map.Scale))
            throw new ArgumentException("Unknown trial map");
        var levels=options[7].Split(',').Select(x=>Enum.Parse<ShorePlayer>(x,true)).ToArray();
        int n=levels.Length;
        string teams=options.Length>=10 ? options[9] : new string('0',n);
        if(n<2 || n>map.Capacity || rotation<0 || rotation>=map.Capacity || limit<1 || interval<0 ||
           teams.Length!=n || levels.Any(x=>x<ShorePlayer.Easy || !Enum.IsDefined(x)))
            throw new ArgumentOutOfRangeException(nameof(options));
        var lobby=new ShoreLobby("Host",false);
        lobby.SetMap(map,false);
        var slots=Roster(n);
        var stats=new Result[n];
        for(int i=0;i<slots.Length;i++)
        {
            if(i>=map.Capacity){slots[i]=lobby.Seats[i];continue;}
            int camp=(lobby.Seats[i].Start+rotation)%map.Capacity;
            slots[i]=slots[i].With(start:camp);
            if(i>=n)continue;
            slots[i]=slots[i].With(player:i==0?ShorePlayer.Human:levels[i],team:teams[i]-'0');
            stats[i]=new Result{Level=levels[i].ToString(),Camp=camp,Team=slots[i].Team};
        }
        int opening=options.Length>=11 ? int.Parse(options[10]) : 0;
        var sim=World(new ShoreRules(slots,seed,map:map,openingOffset:opening)).sim;
        Check(sim.SetSteward(Tribe.Blue,levels[0]),"Seat zero in a trial must be automated");
        ShoreObservation.Track(sim,stats);
        for(int turn=1;turn<=limit && !sim.SkirmishEnded;turn++)
        {
            sim.Tick();
            const int minute=60*ShoreRules.NormalTurnsPerSecond;
            bool sample=interval>0 ? turn%interval==0 :
                turn%minute==0 && turn/minute is 1 or 2 or 3 or 5 or 10 or 20;
            for(int i=0;i<n;i++)
            {
                var row=stats[i];
                if(row.Lost>0)continue;
                var tribe=(Tribe)i;
                if(sim.TribeDefeated(tribe))
                {
                    row.Lost=turn;
                    row.Place=1+Enumerable.Range(0,n).Count(j=>!sim.TribeDefeated((Tribe)j));
                }
                var leader=sim.LeaderOf(tribe);
                if(leader.IsAlive && leader.InGuardTower)
                {
                    row.WatchTurns++;
                    if(row.FirstWatch==0)row.FirstWatch=turn;
                }
                if(!sample && turn%180!=0 && turn<limit && !sim.SkirmishEnded)continue;
                int count=sim.TribePopulation(tribe);
                row.Peak=Math.Max(count,row.Peak);
                if(!sample && turn<limit && !sim.SkirmishEnded)continue;
                var units=new int[6];
                foreach(var person in sim.TrialPeople(tribe))
                    if(person.IsAlive && !person.IsGhost)units[(int)person.Role]++;
                var sites=new int[16];
                int plans=0;
                foreach(var site in sim.Dwellings)
                {
                    if(site.Tribe!=tribe || site.IsGuardPost || site.Dismantling)continue;
                    if(!site.Complete)plans++;
                    else if((uint)site.Model<sites.Length)sites[site.Model]++;
                }
                row.Samples.Add(new{turn,count,capacity=sim.HousingCapacity(tribe),units,sites,plans,
                    wild=row.Wild,kills=row.Kills,deaths=row.Deaths,raids=sim.StrategyOf(tribe).attacks,
                    x=(int)leader.X,z=(int)leader.Z,inside=leader.IsInsideHut,alive=leader.IsAlive,
                    paid=(int[])row.Paid.Clone(),trained=(int[])row.Trained.Clone()});
            }
        }
        for(int i=0;i<n;i++)
        {
            var row=stats[i];
            var play=sim.StrategyOf((Tribe)i);
            row.Won=sim.Won((Tribe)i);
            if(row.Won)row.Place=1;
            row.FirstRaid=play.started;
            row.Raids=play.attacks;
        }
        var match=new{seed,layout=map.Layout.ToString(),scale=map.Scale.ToString(),capacity=map.Capacity,
            totems=map.Totems,rotation,opening,limit,turn=sim.TickNumber,ended=sim.SkirmishEnded,side=sim.WinningSide,stats};
        Console.WriteLine(JsonSerializer.Serialize(match,new JsonSerializerOptions{IncludeFields=true}));
    }
}
