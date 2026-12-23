namespace PopulousRemake
{
    internal sealed partial class InfernoOpening
    {
        internal bool LastAttack;
    }

    public sealed partial class IslandSimulation
    {
        private readonly int[] lossesToBlue=new int[4];

        // All three Inferno scripts issue GIVE_UP_AND_SULK. The remaining people
        // receive ATTACK_TARGET against the human Shaman and the village stops work.
        private bool AdvanceLastAttack(InfernoOpening plan)
        {
            bool starting=!plan.LastAttack;
            if (starting)
            {
                if (((TickNumber+(int)plan.Owner-1)&63)!=0 || lossesToBlue[(int)plan.Owner]<=10 ||
                    TribePopulation(plan.Owner)>=8 || dwellings.Exists(site=>site.Tribe==plan.Owner && site.IsHouse && site.Complete))
                    return false;
                plan.LastAttack=true;
                expeditions.RemoveAll(party=>party.Plan==plan);
            }
            else if ((TickNumber&15)!=0) return true;

            foreach (var person in enemies)
            {
                if (person.Tribe!=plan.Owner || !person.IsAlive || person.IsGhost) continue;
                if (starting && !person.InCombat)
                {
                    ClearCurrentOrder(person);
                    if (!person.IsAirborne) person.Stop();
                }
                if (!Shaman.IsAlive || person.IsAirborne || person.GroundShoved || person.IsPanicking || person.InCombat ||
                    person.IsDrowning || person.VoyageTarget==Shaman) continue;
                if (Shaman.Sheltered && Shaman.Residence!=null)
                {
                    // The native party waits outside the garrison. Its person-target
                    // command leaves the shelter and its occupant unharmed.
                    var home=Shaman.Residence.Construction;
                    if (person.HasAttackOrder && person.AttackTarget==Shaman) CancelAttack(person);
                    if (person.Boat==null && !person.HasAttackOrder)
                        SetMoveGoal(person,GridRoutes.Nearest(home.ExitX,world.Size),GridRoutes.Nearest(home.ExitZ,world.Size));
                    continue;
                }
                if (person.HasAttackOrder && person.AttackTarget==Shaman) continue;
                OrderTribalAttack(person,Shaman);
            }
            return true;
        }
    }
}
