namespace PopulousRemake
{
    internal enum LevelStat
    {
        FightsWon,FightsLost,TribesDestroyed,FollowersKilled,BuildingsDestroyed,ShamanKills,
        FollowersLost,BuildingsLost,ShamanDeaths,VaultsRaided
    }

    public sealed partial class IslandSimulation
    {
        private readonly int[,] levelCounts=new int[4,10];
        internal int LevelCount(Tribe tribe,LevelStat stat) => levelCounts[(int)tribe,(int)stat];

        private void CountStat(Tribe? tribe,LevelStat stat)
        {
            if (tribe is Tribe owner && ActiveTribe(owner))
                levelCounts[(int)owner,(int)stat]++;
        }

        private void CountPersonLoss(SimUnit person,Tribe? attacker,bool countFightWin)
        {
            if (person.IsGhost) return;
            if (countFightWin && person.InCombat && person.TribalFight is TribalFight fight)
                CountStat(fight.WinnerAfter(person),LevelStat.FightsWon);
            bool shaman=person.Role==UnitRole.Shaman;
            CountStat(person.Tribe,shaman ? LevelStat.ShamanDeaths : LevelStat.FollowersLost);
            CountStat(attacker,shaman ? LevelStat.ShamanKills : LevelStat.FollowersKilled);
        }
    }
}
