using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    // Optional benchmark. Rotate the featured difficulty through every seat
    // on the same terrain. Wins are reported, never asserted for one seed.
    private static void Difficulty(string[] args)
    {
        int index=Array.IndexOf(args,"difficulty");
        if(index<0 || index+4>=args.Length)
            throw new ArgumentException("difficulty <players> <seed> <featured> <others> [rotate <camp>] [turns <limit>] [layout <0-7>] [scale <0-4>] [camps <4|6|8>] [plain]");
        int n=int.Parse(args[index+1]);
        int seed=int.Parse(args[index+2]);
        var level=Enum.Parse<ShorePlayer>(args[index+3]);
        var rest=Enum.Parse<ShorePlayer>(args[index+4]);
        int Option(string name,int fallback)
        {
            int option=Array.IndexOf(args,name);
            if(option<0)return fallback;
            if(option+1==args.Length)throw new ArgumentException("Missing value for "+name);
            return int.Parse(args[option+1]);
        }
        int offset=Option("rotate",0),limit=Option("turns",54000);
        var map=new ShoreMap((ShoreLayout)Option("layout",0),(ShoreScale)Option("scale",0),Option("camps",8),!args.Contains("plain"));
        var lobby=new ShoreLobby("Host",false);
        lobby.SetMap(map,false);
        if(n<2 || n>map.Capacity || offset<0 || offset>=map.Capacity || limit<1)throw new ArgumentOutOfRangeException();
        if(level is <ShorePlayer.Easy or >ShorePlayer.Brutal || rest is <ShorePlayer.Easy or >ShorePlayer.Brutal)
            throw new ArgumentException("Use Easy, Medium, Hard or Brutal.");
        for(int player=0;player<n;player++)
        {
            var slots=Roster(n,1,rest);
            // Rotate closed camps too so that each start is still unique.
            for(int i=0;i<map.Capacity;i++)
                slots[i]=slots[i].With(start:(lobby.Seats[i].Start+offset)%map.Capacity);
            for(int i=map.Capacity;i<slots.Length;i++)slots[i]=lobby.Seats[i];
            if(player!=0)slots[player]=slots[player].With(player:level);
            var sim=World(new ShoreRules(slots,seed,map:map)).sim;
            sim.SetSteward(Tribe.Blue,player==0 ? level : rest);
            var tribe=(Tribe)player;
            int angel=-1,volcano=-1;
            sim.ShrineClaimed+=(owner,spell)=>
            {
                if(spell==EightShores.Angel)angel=(int)owner;
                if(spell==EightShores.Volcano)volcano=(int)owner;
            };
            int eliminated=0,place=0;
            for(int turn=0;turn<limit && !sim.SkirmishEnded;turn++)
            {
                sim.Tick();
                if(eliminated==0 && sim.TribeDefeated(tribe))
                {
                    eliminated=sim.TickNumber;
                    place=1+Enumerable.Range(0,n).Count(i=>!sim.TribeDefeated((Tribe)i));
                }
            }
            var play=sim.StrategyOf(tribe);
            Console.WriteLine($"Match,{seed},{n},{player},{level},{rest},{sim.TickNumber},{sim.WinningSide},{(sim.Won(tribe)?1:0)},{eliminated},{(place!=0 ? place : sim.Won(tribe)?1:0)},{play.started},{play.attacks},{play.casts},{play.pupils},{slots[player].Start},{angel},{volcano}");
        }
    }
}
