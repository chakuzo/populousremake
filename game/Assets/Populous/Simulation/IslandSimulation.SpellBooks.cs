namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // A spell can remain in flight when another tribe casts the same
        // spell. Reserve in the caster's book, pay from that book on impact.
        private sealed class SpellBook
        {
            internal int[] Mana, Gifts;
            internal readonly int[] Ready=new int[22];
            internal int Charging, BeforeFocus=-1, LastAward=-1;
            internal readonly int[] Reserved=new int[22];
            internal int? Blast, Lightning, Swarm;
            internal int Ground=-100, Disaster=-100, Flatten=-100;
            internal bool UsedBridge;
            internal RisingBridge Bridge;
            internal LandBridgeFlight Flight;
            internal SpellPhase Phase;
            internal int Age, Windup=NearReleaseTicks;
            internal SpellApproach Approach;
            internal SpellBook() => Ready[12]=1;
        }

        private SpellBook[] books={new SpellBook()};
        private SpellBook Book => books[(int)Commander];

        private void DeliverShot(Tribe owner,int model)
        {
            if(!OnShores && owner!=Tribe.Blue)return;
            using var authority=As(owner);
            Book.Reserved[model]--;
            SpendSpellShot(model);
        }

        private bool Casting(SimUnit person)
        {
            if(!OnShores)return person==Shaman && IsShamanCasting;
            if(person?.Role!=UnitRole.Shaman || person.IsGhost || !Shores.Playing(person.Tribe))return false;
            using var authority=As(person.Tribe);
            return IsShamanCasting;
        }

        private bool AdvanceBridges()
        {
            if(!OnShores)return AdvanceSpell();
            bool changed=false;
            for(int i=0;i<books.Length;i++)
            {
                if(books[i].Bridge==null)continue;
                using var authority=As((Tribe)i);
                changed|=AdvanceSpell();
            }
            return changed;
        }

        private void AdvanceApproaches(bool changed)
        {
            for(int i=0;i<books.Length;i++)
            {
                if(books[i].Approach==null)continue;
                using var authority=As((Tribe)i);
                AdvancePlayerSpellApproach(changed);
            }
        }
    }
}
