namespace PopulousRemake
{
    // Shared islands have two permanent deep channels. Keep the actual
    // height samples at sea level, so targeting, footing, the coast texture
    // and ship routes all agree, even when spells overlap.
    internal sealed class OceanFloor : IPlayfield, ICellNavigation
    {
        private readonly IPlayfield terrain;
        private readonly ICellNavigation navigation;
        private readonly ShoreMap design;

        internal OceanFloor(IPlayfield terrain,ShoreMap design)
        {
            this.terrain=terrain;
            navigation=(ICellNavigation)terrain;
            this.design=design;
        }

        public int Size=>terrain.Size;
        public int WaterHeight=>terrain.WaterHeight;
        public BuildingPlots Buildings=>terrain.Buildings;
        public bool UsesCellHeights=>navigation.UsesCellHeights;
        public uint FootingRevision=>navigation.FootingRevision;
        public WalkCell WalkCell(int x,int z)=>navigation.WalkCell(x,z);
        public ushort ShoreMask(int x,int z)=>navigation.ShoreMask(x,z);
        public int WalkHeight(int x,int z)=>navigation.WalkHeight(x,z);
        public int GetHeight(int x,int z)=>terrain.GetHeight(x,z);
        public void SetHeight(int x,int z,int height)
        {
            if(!design.DeepChannel(x-.5,z-.5))terrain.SetHeight(x,z,height);
        }
    }
}
