using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // Canonical storage and simulation order never depend on who is
        // looking at the map. These indexes only append, including after
        // births, conversions and new ghosts. Corpses keep their old IDs.
        private sealed class Household
        {
            internal SimUnit Leader;
            internal readonly List<SimUnit> Followers=new();
            internal readonly List<SimUnit> Others=new();
        }

        private Household[] households;
        private Tribe acting;
        internal Tribe Commander => acting;
        internal Tribe Viewer { get; private set; }
        internal SimUnit LeaderOf(Tribe seat) => !OnShores ? Shaman : households[(int)seat].Leader;
        internal SimUnit Leader => LeaderOf(Commander);
        internal SimUnit MyShaman => LeaderOf(Viewer);
        internal IReadOnlyList<SimUnit> MyPeople => OnShores ? households[(int)Viewer].Followers : Braves;
        internal int MyPeopleCount => OnShores ? MyPeople.Count : ActiveBraveCount;
        internal int MyLivingCount
        {
            get
            {
                if(!OnShores)return LivingBraveCount;
                int count=0;
                foreach(var unit in households[(int)Viewer].Followers)
                    if(unit.IsAlive && !unit.IsGhost)count++;
                return count;
            }
        }
        internal IReadOnlyList<SimUnit> OtherPeople => OnShores ? households[(int)Viewer].Others : Enemies;
        private List<SimUnit> Followers => OnShores ? households[(int)Commander].Followers : braves;
        private List<SimUnit> Others => OnShores ? households[(int)Commander].Others : enemies;

        private void IndexTribes()
        {
            households=new Household[TribeSlots];
            for(int i=0;i<households.Length;i++)households[i]=new Household();
            IndexPerson(Shaman);
            foreach(var person in braves)IndexPerson(person);
            foreach(var person in enemies)IndexPerson(person);
        }

        private void IndexPerson(SimUnit person)
        {
            if(households==null)return;
            for(int i=0;i<households.Length;i++)
            {
                if((Tribe)i!=person.Tribe)households[i].Others.Add(person);
                else if(person.Role==UnitRole.Shaman && !person.IsGhost)households[i].Leader=person;
                else households[i].Followers.Add(person);
            }
        }

        private void IndexGraduate(SimUnit person,SimUnit graduate)
        {
            if(!OnShores)return;
            for(int i=0;i<households.Length;i++)
            {
                var roster=(Tribe)i==person.Tribe ? households[i].Followers : households[i].Others;
                roster[roster.IndexOf(person)]=graduate;
            }
        }

        internal void SetViewer(Tribe seat)
        {
            if(!OnShores || !Shores.Playing(seat))throw new ArgumentException("That seat is empty.");
            Viewer=acting=seat;
        }

        // A scoped actor for UI orders, AI and the host's input stream. Each
        // turn starts with the same actor even on an eighth player's PC.
        internal readonly struct Authority : IDisposable
        {
            private readonly IslandSimulation world;
            private readonly Tribe previous;
            internal Authority(IslandSimulation sim,Tribe seat)
            {
                world=sim;
                previous=sim.acting;
                sim.acting=seat;
            }
            public void Dispose()=>world.acting=previous;
        }

        internal Authority As(Tribe seat) => new(this,seat);

        private void AdvanceOtherOrders()
        {
            foreach(var person in enemies)
            {
                if(person.CommandList==null)continue;
                using var turn=As(person.Tribe);
                AdvanceCommandList(person);
            }
        }
    }
}
