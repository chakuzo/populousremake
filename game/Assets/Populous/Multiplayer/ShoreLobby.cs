using System;

namespace PopulousRemake
{
    internal enum ShorePick : byte { Team, Camp, Clan }

    // The lobby negotiates freely. Only its immutable snapshot is ever
    // read by a match, even when players disconnect or seats change hands.
    internal sealed class ShoreLobby
    {
        private static readonly int[] four={0,2,1,3,4,5,6,7}, six={0,3,2,5,1,4,6,7}, eight={0,4,2,6,1,5,3,7};
        private static int[] CampOrder(int capacity)=>capacity switch {4=>four,6=>six,_=>eight};
        internal int CampAtRow(int row)=>CampOrder(Map.Capacity)[row];
        internal readonly ShoreSeat[] Seats=new ShoreSeat[ShoreRules.Seats];
        internal int Seed=ShoreRules.StandardSeed,OpeningOffset,Speed=1,Revision,ReadyMask,PresentMask=1;
        internal int ResumeTurn=-1;
        internal ulong ResumeDigest;
        internal bool Training;
        // The solo organiser still gets the normal camp and colour controls.
        // A local spectator can hand that seat to a computer from turn zero.
        internal ShorePlayer SoloControl=ShorePlayer.Human;
        internal bool Watching=>SoloControl!=ShorePlayer.Human;
        internal ShoreMap Map=ShoreMap.Default;
        internal bool Restoring=>ResumeTurn>=0;
        internal bool Ready(int i)=>(ReadyMask&1<<i)!=0;
        internal bool Present(int i)=>(PresentMask&1<<i)!=0;
        internal int OpenSeat=>Array.FindIndex(Seats,s=>s.Player==ShorePlayer.Open);

        internal ShoreLobby(string host,bool lan)
        {
            for(int i=0;i<Seats.Length;i++)
                Seats[i]=new ShoreSeat(i==0 ? ShorePlayer.Human : lan ? ShorePlayer.Open :
                    i==1 ? ShorePlayer.Medium : ShorePlayer.Closed,0,CampAtRow(i),i,
                    i==0 ? host : i==1 && !lan ? ComputerName(i) : "");
        }

        internal static string ComputerName(int clan)=>ShoreRules.Colour(clan)+" CPU";
        internal static string TeamName(int team)=>team==0 ? "None" : "Team "+team;
        internal static string SpeedName(int speed)=>speed switch { 0=>"Relaxed",2=>"Fast",_=>"Normal" };
        // Game clocks use Normal seconds. Replays and the network always use turns.
        internal const int NormalTurnsPerSecond=ShoreRules.NormalTurnsPerSecond;
        internal static int TurnsPerSecond(int speed)=>speed switch { 0=>6,2=>18,_=>NormalTurnsPerSecond };
        internal static float Rate(int speed)=>TurnsPerSecond(speed)/(float)IslandSimulation.TicksPerSecond;
        // Even when everyone keeps the default name, allies, chat and
        // the results table should unambiguously identify a player.
        internal string UniqueName(string requested,int except=-1)
        {
            string candidate=requested;
            for(int n=2;n<=Seats.Length+1;n++)
            {
                bool used=false;
                for(int i=0;i<Seats.Length;i++)
                    if(i!=except && Seats[i].Active && string.Equals(Seats[i].Name,candidate,StringComparison.OrdinalIgnoreCase))
                    {used=true;break;}
                if(!used)break;
                string suffix=" "+n;
                candidate=ShoreRules.Tidy(requested,ShoreRules.NameLimit-suffix.Length)+suffix;
            }
            return candidate;
        }

        internal void Changed()
        {
            Revision++;
            ReadyMask=0;
        }

        internal string Blocker()
        {
            int first=Seats[0].Team;
            bool rival=false;
            for(int i=1;i<Seats.Length;i++)
            {
                var seat=Seats[i];
                if(!seat.Active)continue;
                // The rival still plays under computer control when the human
                // is absent at restore. Only connected guests need to ready up.
                if(first==0 || seat.Team!=first)rival=true;
                if(seat.Player==ShorePlayer.Human)
                {
                    if(Restoring && !Present(i))continue;
                    if(!Present(i))return "Waiting for "+seat.Name+" to reconnect.";
                    if(!Ready(i))return "Waiting for "+seat.Name+" to ready up.";
                }
            }
            return rival ? null : "Add a rival or choose another team.";
        }

        internal bool CanFit(int capacity)
        {
            for (int i=capacity;i<Seats.Length;i++)
                if (Seats[i].Player==ShorePlayer.Human) return false;
            return true;
        }

        internal bool SetMap(ShoreMap map,bool online)
        {
            if (Map.Equals(map) || !CanFit(map.Capacity)) return false;
            if (Map.Capacity!=map.Capacity)
            {
                int[] order=CampOrder(map.Capacity);
                for(int i=0;i<Seats.Length;i++)
                {
                    if (i>=map.Capacity) Seats[i]=new ShoreSeat(ShorePlayer.Closed,0,i,Seats[i].Clan,"");
                    else if (i>=Map.Capacity) Seats[i]=new ShoreSeat(online ? ShorePlayer.Open : ShorePlayer.Closed,0,order[i],Seats[i].Clan,"");
                    else Seats[i]=Seats[i].With(start:order[i]);
                }
            }
            Map=map;
            Changed();
            return true;
        }

        internal bool Slot(int index,ShorePlayer player,bool lan)
        {
            if(index<=0 || index>=Map.Capacity || player>ShorePlayer.Brutal || player==ShorePlayer.Human ||
                Seats[index].Player==ShorePlayer.Human || !lan && player==ShorePlayer.Open ||
                Seats[index].Player==player)return false;
            var seat=Seats[index];
            Seats[index]=seat.With(player:player,team:seat.Active && player>=ShorePlayer.Easy ? seat.Team : 0,
                name:player>=ShorePlayer.Easy ? UniqueName(ComputerName(seat.Clan),index) : "");
            Changed();
            return true;
        }

        internal int AtCamp(int camp)
        {
            for(int i=0;i<Map.Capacity;i++)if(Seats[i].Start==camp)return i;
            return -1;
        }

        internal int UsingClan(int clan)
        {
            for(int i=0;i<Seats.Length;i++)if(Seats[i].Clan==clan)return i;
            return -1;
        }

        internal bool CanEdit(int actor,int index) =>
            !Restoring && (uint)actor<Map.Capacity && Seats[actor].Player==ShorePlayer.Human &&
            !Ready(actor) && (uint)index<Map.Capacity && (actor==index || actor==0 && Seats[index].Computer);

        // A guest always speaks for their own seat. A host can also move
        // computers, but no individual pick can displace another human.
        internal bool CanPick(int actor,int index,ShorePick field,int value)
        {
            if(!CanEdit(actor,index))return false;
            if(field==ShorePick.Team)return (uint)value<=ShoreRules.Seats && Seats[index].Team!=value;
            if(field!=ShorePick.Camp && field!=ShorePick.Clan)return false;
            int other=field==ShorePick.Camp ? AtCamp(value) : UsingClan(value);
            return other>=0 && other!=index && (Seats[other].Player!=ShorePlayer.Human ||
                field==ShorePick.Camp && other==actor);
        }

        internal bool Pick(int actor,int index,ShorePick field,int value)
        {
            if(!CanPick(actor,index,field,value))return false;
            var seat=Seats[index];
            if(field==ShorePick.Team)Seats[index]=seat.With(team:value);
            else if(field==ShorePick.Camp)
            {
                int other=AtCamp(value);
                Seats[other]=Seats[other].With(start:seat.Start);
                Seats[index]=seat.With(start:value);
            }
            else
            {
                int other=UsingClan(value);
                Seats[other]=Seats[other].With(clan:seat.Clan);
                Seats[index]=seat.With(clan:value);
                // Release both old labels before reserving the new CPU names.
                if(Seats[other].Computer)Seats[other]=Seats[other].With(name:"");
                RenameComputer(index);
                RenameComputer(other);
            }
            Changed();
            return true;
        }

        private void RenameComputer(int index)
        {
            var seat=Seats[index];
            if(seat.Computer)Seats[index]=seat.With(name:UniqueName(ComputerName(seat.Clan),index));
        }

        // Consecutive teammates start on neighbouring shores. Two players
        // in a duel should face each other across the central lagoon.
        internal void Arrange(int sides)
        {
            if(sides is not (0 or 2 or 3 or 4))return;
            int total=0;
            foreach(var player in Seats)if(player.Active)total++;
            sides=Math.Min(sides,total);
            int n=0;
            int used=0;
            for(int i=0;i<Seats.Length;i++)
            {
                if(!Seats[i].Active)continue;
                int side=sides==0 ? 0 : n%sides+1;
                // The first teams get the extra players. Round their
                // blocks up so a third teammate never spills past a rival.
                int camp;
                if (sides==0) camp=(n*Map.Capacity+total/2)/total;
                else
                {
                    int before=side-1;
                    int teammates=before*(total/sides)+Math.Min(before,total%sides);
                    int spacing=(before*(Map.Capacity-total)+sides/2)/sides;
                    camp=teammates+spacing+n/sides;
                }
                used|=1<<camp;
                Seats[i]=Seats[i].With(team:side,start:camp);
                n++;
            }
            for(int i=0;i<Seats.Length;i++)
            {
                if(Seats[i].Active)continue;
                int camp=0;
                while((used&(1<<camp))!=0)camp++;
                used|=1<<camp;
                Seats[i]=Seats[i].With(team:0,start:camp);
            }
            Changed();
        }

        internal ShoreRules Freeze()=>new ShoreRules(Seats,Seed,Training,Map,OpeningOffset);
    }

    internal enum ShoreStage { Joining, Lobby, Loading, Playing, Complete, Failed }

    internal readonly struct ShoreLine
    {
        internal readonly int Author;
        internal readonly string Name,Text;
        internal readonly bool Team;
        internal readonly double Time;
        internal ShoreLine(int author,string name,string text,bool team,double now)
        {
            Author=author;Name=name;Text=text;Team=team;Time=now;
        }
    }

    internal readonly struct ShorePulse
    {
        internal readonly int Author,X,Z;
        internal readonly double Time;
        internal ShorePulse(int author,int x,int z,double now)
        {
            Author=author;X=x;Z=z;Time=now;
        }
    }
}
