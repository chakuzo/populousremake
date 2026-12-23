using System;

namespace PopulousRemake
{
    internal sealed partial class DakiniBuilding
    {
        // Turns from the creation of the native Boat Hut repair effect to its
        // first cut. Rows run out to sea, columns run across the launch channel.
        private static readonly byte[,] ChannelArrival =
        {
            {5,4,1,1,4,5},
            {6,5,4,4,5,6},
            {7,6,6,6,6,7},
            {7,7,7,7,7,7},
            {8,8,8,8,8,8},
            {9,9,9,9,9,9}
        };

        internal int ChannelStart { get; private set; } = -1;

        private (int x,int z) SlipwayPoint(int row,int col,int size)
        {
            int dx=col-2,dz=row+2;
            (dx,dz)=Settlement.Orientation switch
            {
                1=>(dz,1-dx),
                2=>(1-dx,1-dz),
                3=>(1-dz,dx),
                _=>(dx,dz)
            };
            return (GridRoutes.Wrap(X+dx,size),GridRoutes.Wrap(Z+dz,size));
        }

        internal void CheckSlipway(IPlayfield land,int turn,bool grading)
        {
            if (grading && (TimeSlice(turn)&63)!=0) return;
            for (int row=0;row<6;row++)
            for (int col=0;col<6;col++)
            {
                var (x,z)=SlipwayPoint(row,col,land.Size);
                if (land.GetHeight(x,z)<=land.WaterHeight) continue;
                ChannelStart=turn;
                return;
            }
        }

        internal bool ClearSlipway(IPlayfield land,int turn)
        {
            int age=turn-ChannelStart;
            bool moved=false;
            for (int row=0;row<6;row++)
            for (int col=0;col<6;col++)
            {
                if (age<ChannelArrival[row,col]) continue;
                var (x,z)=SlipwayPoint(row,col,land.Size);
                int h=land.GetHeight(x,z);
                if (h<=land.WaterHeight) continue;
                int depth=8*(1+Math.Min(col,5-col));
                land.SetHeight(x,z,Math.Max(land.WaterHeight,h-depth));
                moved=true;
            }
            if (!moved && age>=9) ChannelStart=-1;
            return moved;
        }
    }
}
