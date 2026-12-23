namespace PopulousRemake
{
    internal static partial class GridRoutes
    {
        // For questions of reachability, edge prices and the route itself do
        // not matter. Continue one outward search for multiple destinations
        // from the same start. Steep final cells are directed edges, so this
        // deliberately uses the same traversal predicate as a walking order.
        internal sealed class Reach
        {
            private readonly IPlayfield land;
            private readonly bool reverse;
            private readonly ICellNavigation navigation;
            private readonly int[] queue,marks;
            private int read,write,generation,origin=-1;
            private uint terrain,buildings;
            private bool cells;

            internal Reach(IPlayfield world,bool reverse=false)
            {
                land=world;
                this.reverse=reverse;
                navigation=world as ICellNavigation;
                marks=new int[world.Size*world.Size];
                queue=new int[marks.Length];
            }

            internal bool From(int x,int z,int tx,int tz)
            {
                int size=land.Size,start=z*size+x,goal=tz*size+tx;
                if((uint)goal>=marks.Length || (uint)start>=marks.Length)return false;
                if(start==goal)return true;
                if(land.Buildings.Contains(tx,tz))return false;
                if(origin!=start || navigation==null || terrain!=navigation.FootingRevision ||
                    buildings!=land.Buildings.Revision || cells!=navigation.UsesCellHeights)
                {
                    if(generation==int.MaxValue)
                    {
                        System.Array.Clear(marks,0,marks.Length);
                        generation=0;
                    }
                    origin=start;
                    terrain=navigation?.FootingRevision??0;
                    cells=navigation?.UsesCellHeights??false;
                    buildings=land.Buildings.Revision;
                    read=0;write=1;
                    queue[0]=start;
                    marks[start]=++generation;
                }
                while(marks[goal]!=generation && read<write)
                {
                    int current=queue[read++],cx=current%size,cz=current/size;
                    for(int i=0;i<StepX.Length;i++)
                    {
                        int nx=Wrap(cx+StepX[i],size),nz=Wrap(cz+StepZ[i],size);
                        int next=nz*size+nx;
                        if(marks[next]==generation)continue;
                        // A tree can be downhill from a door without a way
                        // back up. Search backwards from the drop-off point.
                        if(reverse ? !CanTraverse(land,nx,nz,cx,cz) : !CanTraverse(land,cx,cz,nx,nz))continue;
                        marks[next]=generation;
                        queue[write++]=next;
                    }
                }
                return marks[goal]==generation;
            }
        }
    }
}
