namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal WoodSource ArsonWood;
        internal int ArsonStart=-1;
    }

    public sealed partial class IslandSimulation
    {
        internal event System.Action<WoodSource> TimberIgnited;

        internal bool OrderBurnTimber(SimUnit spy,WoodSource source)
        {
            if (!IsFourTribeMatch || SkirmishEnded || spy?.Role!=UnitRole.Spy || spy.IsGhost ||
                !InRoster(spy) || !CanAttend(spy) || CommittedToEncounter(spy) || spy.Boat!=null || source==null ||
                source.Wood<100 || source.Unavailable || !woodSources.Contains(source)) return false;
            if (spy.ArsonWood==source) return true;
            if (!CanReachCell(spy,source.X,source.Z)) return false;
            ClearCurrentOrder(spy);
            spy.ArsonWood=source;
            SetMoveGoal(spy,source.X,source.Z);
            return true;
        }

        private void AdvanceTimberArson(SimUnit spy)
        {
            var wood=spy.ArsonWood;
            int age=TickNumber-spy.ArsonStart;
            if (!CanAttend(spy) || wood.Wood<100 || wood.Unavailable)
            {
                CancelSabotage(spy);
                return;
            }
            if (spy.ArsonStart<0)
            {
                if (CellDistance(spy.X,spy.Z,wood.X,wood.Z)>.34f) return;
                spy.Stop();
                Face(spy,wood.X,wood.Z);
                spy.ArsonStart=TickNumber;
                return;
            }
            // The same twelve drawings are used at a tree, a loose pile and a hut.
            // For timber the scenery starts burning on the last drawing itself.
            if (age==23) IgniteTimber(wood,2);
        }

        private void IgniteTimberCell(float x,float z)
        {
            int tx=GridRoutes.Nearest(x,world.Size),tz=GridRoutes.Nearest(z,world.Size);
            for (int i=woodSources.Count-1;i>=0;i--)
            {
                var wood=woodSources[i];
                if (wood.X==tx && wood.Z==tz) IgniteTimber(wood,1);
            }
        }

        private void IgniteTimber(WoodSource wood,int lossDelay)
        {
            if (wood.Burning || wood.Flight!=null || wood.Wood<100) return;
            wood.SinkTurn=-1;
            wood.BurnTurn=TickNumber;
            wood.FirstBurnLoss=TickNumber+lossDelay;
            TimberIgnited?.Invoke(wood);
            ReleaseTimberCollectors(wood);
        }

        private void ReleaseTimberCollectors(WoodSource wood)
        {
            void ReleaseCollector(SimUnit person)
            {
                if (person.Source!=wood) return;
                if (person.ManualTimber) CancelManualTimber(person);
                else
                {
                    ReleaseWork(person);
                    Work(person,HutWorkAction.WaitForWork,1);
                }
                person.Stop();
            }
            foreach (var person in braves) ReleaseCollector(person);
            foreach (var person in enemies) ReleaseCollector(person);
        }

        private void ConsumeBurningTimber(WoodSource source)
        {
            if (TickNumber<source.FirstBurnLoss) return;
            if (source.IsLoose)
                source.Wood=source.Wood>100 ? 100 : 0;
            else
            {
                source.Wood=System.Math.Min(400,source.Wood-4);
                if (source.Wood<100)
                {
                    source.Wood=0;
                    source.SaplingTurn=TickNumber+4000;
                }
            }
        }
    }
}
