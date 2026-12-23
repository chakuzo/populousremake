using System;

namespace PopulousRemake
{
    internal enum ShorePlayer : byte { Closed, Open, Human, Easy, Medium, Hard, Brutal }

    internal readonly struct ShoreSeat
    {
        internal readonly ShorePlayer Player;
        // Seat index owns orders, diplomacy and reconnect rights. Start is a
        // location on this map. Clan selects a persistent colour and mask.
        internal readonly int Team, Start, Clan;
        internal readonly string Name;
        internal bool Active => Player>=ShorePlayer.Human;
        internal bool Computer => Player>=ShorePlayer.Easy;
        internal ShoreSeat(ShorePlayer player,int team,int start,int clan,string name)
        {
            Player=player; Team=team; Start=start; Clan=clan; Name=name??string.Empty;
        }

        internal ShoreSeat With(ShorePlayer? player=null,int? team=null,int? start=null,int? clan=null,string name=null) =>
            new(player??Player,team??Team,start??Start,clan??Clan,name??Name);
    }

    // Only this frozen roster enters a game. Free-for-all is a distinct side
    // for every unteamed seat. Empty slots never become mid-game allies.
    internal sealed class ShoreRules
    {
        internal const int Seats=8;
        internal const int NormalTurnsPerSecond=9;
        internal const int OpeningCount=8;
        internal readonly int OpeningOffset;
        internal readonly ShoreMap Map;
        internal const int StandardSeed=7319;
        internal const int NameLimit=18;
        internal const int DefaultPort=27846;
        internal readonly int Seed;
        internal readonly bool Training;
        internal readonly int ActiveCount, Humans;
        internal readonly int StartMask;
        private readonly ShoreSeat[] seats;
        internal ShoreSeat this[int i] => seats[i];
        internal ShoreSeat this[Tribe t] => seats[(int)t];
        internal bool Playing(Tribe tribe) => (uint)tribe<Seats && seats[(int)tribe].Active;
        internal int SideOf(Tribe tribe) => !Playing(tribe)?-1:
            this[tribe].Team==0?Seats+(int)tribe:this[tribe].Team-1;
        internal bool Allies(Tribe a,Tribe b) => a==b ||
            Playing(a) && Playing(b) && this[a].Team>0 && this[a].Team==this[b].Team;
        internal bool Hostile(Tribe a,Tribe b) => Playing(a) && Playing(b) && !Allies(a,b);
        internal static bool BonusOnly(int model) => model is 18 or 20 or 21;
        internal static bool ShrineOnly(int model) => model is 13 or 16;

        internal ShoreRules(ShoreSeat[] roster,int seed=StandardSeed,bool training=false,ShoreMap map=default,int openingOffset=0)
        {
            if(roster==null || roster.Length!=Seats)throw new ArgumentException("Eight seats are required.");
            if(seed is <1 or >999999)throw new ArgumentOutOfRangeException(nameof(seed));
            if(training && !map.Totems)throw new ArgumentException("Training includes both totem powers.");
            if((uint)openingOffset>=OpeningCount)throw new ArgumentOutOfRangeException(nameof(openingOffset));
            OpeningOffset=openingOffset;
            Seed=seed;
            Map=map;
            Training=training;
            seats=(ShoreSeat[])roster.Clone();
            int occupied=0,claimed=0;
            bool opposition=false;
            for(int i=0;i<Seats;i++)
            {
                var seat=seats[i];
                if(seat.Player>ShorePlayer.Brutal || (uint)seat.Team>Seats || (uint)seat.Start>=Seats ||
                    (occupied&(1<<seat.Start))!=0)throw new ArgumentException("Invalid seat, team or starting position.");
                if (i>=Map.Capacity && seat.Player!=ShorePlayer.Closed ||
                    (i<Map.Capacity)!=(seat.Start<Map.Capacity))
                    throw new ArgumentException("Seat outside the chosen map.");
                if((uint)seat.Clan>=Seats || (claimed&1<<seat.Clan)!=0)
                    throw new ArgumentException("Each tribe must be unique.");
                claimed|=1<<seat.Clan;
                occupied|=1<<seat.Start;
                if(!seat.Active)
                {
                    seats[i]=new ShoreSeat(ShorePlayer.Closed,0,seat.Start,seat.Clan,"");
                    continue;
                }
                if(string.IsNullOrWhiteSpace(seat.Name) || seat.Name.Length>NameLimit)
                    throw new ArgumentException("Enter a player name of up to 18 characters.");
                StartMask|=1<<seat.Start;
                ActiveCount++;
                if(seat.Player==ShorePlayer.Human)Humans++;
                if(i!=0 && !Allies(Tribe.Blue,(Tribe)i))opposition=true;
            }
            if(seats[0].Player!=ShorePlayer.Human)throw new ArgumentException("The host needs the first seat.");
            if(training && Humans!=1)throw new ArgumentException("Training is a single-player match.");
            if(!opposition)throw new ArgumentException("Add an opponent or put someone on another team.");
        }

        internal Tribe BannerFor(Tribe owner) => (uint)owner<Seats ? (Tribe)this[owner].Clan : owner;

        internal static string Colour(int clan) => clan switch
        {
            0=>"Blue",1=>"Red",2=>"Gold",3=>"Green",4=>"Violet",5=>"Orange",6=>"Teal",7=>"Ivory",_=>"Neutral"
        };

        internal static string Tidy(string raw,int max=NameLimit)
        {
            if(string.IsNullOrWhiteSpace(raw))return "";
            var chars=new char[Math.Min(max,raw.Length)];
            int n=0;
            foreach(char ch in raw)
            {
                if(n>=chars.Length)break;
                if(char.IsControl(ch) || char.IsSurrogate(ch) || ch=='<' || ch=='>')continue;
                if(char.IsWhiteSpace(ch))
                {
                    if(n!=0 && chars[n-1]!=' ')chars[n++]=' ';
                }
                else if(char.GetUnicodeCategory(ch)!=System.Globalization.UnicodeCategory.Format)chars[n++]=ch;
            }
            return new string(chars,0,n).Trim();
        }
    }
}
