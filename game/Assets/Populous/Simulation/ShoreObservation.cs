using System;

namespace PopulousRemake
{
    // Read-only counters for a solo audience or an offline match trial.
    // Events are counted when an action takes effect. Ordering a trainee
    // or aiming a spell earns no credit. These counters never steer play.
    internal class ShoreObservation
    {
        public int Wild,Kills,Deaths,Mana,Angel,Volcano;
        public int Inspected,Challenged,Torches,Ignitions,Shots;
        public readonly int[] Preached=new int[6],Trained=new int[6],FirstGraduate=new int[6];
        public readonly int[] Paid=new int[22],FirstCast=new int[22];

        internal static ShoreObservation[] Track(IslandSimulation sim,ShoreObservation[] rows=null)
        {
            if(rows==null)
            {
                rows=new ShoreObservation[ShoreRules.Seats];
                for(int i=0;i<rows.Length;i++)rows[i]=new ShoreObservation();
            }
            sim.SpyInspected+=(tribe,challenged)=>
            {
                var row=rows[(int)tribe];
                row.Inspected++;
                if(challenged)row.Challenged++;
            };
            sim.SermonSound+=(unit,cue)=>
            {
                if(cue=="CONVERT")rows[(int)unit.Tribe].Preached[(int)unit.Role]++;
            };
            sim.SpyIgnited+=tribe=>rows[(int)tribe].Ignitions++;
            sim.SpyLitFire+=spy=>rows[(int)spy.Tribe].Torches++;
            sim.FirewarriorFired+=archer=>rows[(int)archer.Tribe].Shots++;
            sim.SpellSpent+=(tribe,model)=>
            {
                var row=rows[(int)tribe];
                if(++row.Paid[model]==1)row.FirstCast[model]=sim.TickNumber;
            };
            sim.SettlementTrained+=(_,unit)=>
            {
                var row=rows[(int)unit.Tribe];
                int role=(int)unit.Role;
                if(++row.Trained[role]==1)row.FirstGraduate[role]=sim.TickNumber;
            };
            sim.WildmanConverted+=(_,tribe)=>rows[(int)tribe].Wild++;
            sim.ShrineClaimed+=(tribe,model)=>
            {
                if(model==EightShores.Angel)rows[(int)tribe].Angel=sim.TickNumber;
                if(model==EightShores.Volcano)rows[(int)tribe].Volcano=sim.TickNumber;
            };
            sim.Report+=notice=>
            {
                if(notice.Kind!=IslandEvent.Shaman)return;
                rows[(int)notice.Owner].Deaths++;
                if(notice.Victor is not Tribe winner)return;
                rows[(int)winner].Kills++;
                rows[(int)winner].Mana+=notice.Mana;
            };
            return rows;
        }
    }
}
