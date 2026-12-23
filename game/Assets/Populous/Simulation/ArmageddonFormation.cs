using System.Collections.Generic;
using System.Linq;

namespace PopulousRemake
{
    // Positions and arrival order use different role priorities. Warriors stand
    // in front, but each tribe sends its Braves to their places first.
    internal sealed class ArmageddonFormation
    {
        internal readonly SimUnit[] Shamans;
        internal readonly List<(SimUnit person, int slot)>[] Followers;
        internal readonly int FirstArrival, BattleTurn;

        internal ArmageddonFormation(int impact, IEnumerable<SimUnit> people,int seats=4)
        {
            Shamans=new SimUnit[seats];
            Followers=new List<(SimUnit,int)>[seats];
            for(int i=0;i<seats;i++)Followers[i]=new();
            FirstArrival = (impact + 155) & ~3;
            int last = FirstArrival + 4;
            foreach (var tribe in people.Where(p => p.IsAlive && !p.IsGhost).GroupBy(p => p.Tribe))
            {
                int side = (int)tribe.Key;
                if ((uint)side >= seats) continue;
                var followers = Followers[side];
                int warriors = tribe.Count(p => p.Role == UnitRole.Warrior);
                int braves = tribe.Count(p => p.Role == UnitRole.Brave);
                foreach (var person in tribe.OrderBy(p => ArrivalOrder(p.Role)))
                {
                    if (person.Role == UnitRole.Shaman)
                    {
                        person.ArenaArrival=impact+129;
                        Shamans[side] = person;
                        continue;
                    }
                    int slot = followers.Count;
                    if (person.Role == UnitRole.Brave) slot += warriors;
                    else if (person.Role == UnitRole.Warrior) slot -= braves;
                    person.ArenaArrival=FirstArrival+(side==0 ? 8*followers.Count : 4+4*followers.Count);
                    followers.Add((person,slot));
                }
                if (followers.Count > 0)
                    last = System.Math.Max(last, FirstArrival + 4 + (followers.Count - 1) * (side == 0 ? 8 : 4));
            }
            BattleTurn = last + 146;
        }

        private static int ArrivalOrder(UnitRole role) => role switch
        {
            UnitRole.Brave => 0, UnitRole.Warrior => 1, UnitRole.Preacher => 2,
            UnitRole.Spy => 3, UnitRole.Firewarrior => 4, _ => 5
        };

        internal static (int x,int z) Offset(int side,int slot)
        {
            if(side>=4)
            {
                int centre=256+512*(side-4);
                int angle=slot<0?-113:-85+28*(slot%6);
                int radius=slot<0?3392:2560+160*(slot/6);
                return LandBridgeFlight.OffsetAtAngle((centre+angle)&2047,radius);
            }
            int facing = side switch { 1 => 1024, 2 => 512, 3 => 1536, _ => 0 };
            if (slot < 0) return LandBridgeFlight.OffsetAtAngle((facing - 113) & 2047,3392);
            var arc = LandBridgeFlight.OffsetAtAngle((facing - 85 + 28 * (slot % 6)) & 2047,2560);
            int row = 160 * (slot / 6);
            return side switch
            {
                1 => (arc.x,arc.z-row), 2 => (arc.x+row,arc.z),
                3 => (arc.x-row,arc.z), _ => (arc.x,arc.z+row)
            };
        }
    }
}
