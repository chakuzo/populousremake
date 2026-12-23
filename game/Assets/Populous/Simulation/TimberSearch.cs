using System;

namespace PopulousRemake
{
    internal static class TimberSearch
    {
        internal const int Budget=80000;
        internal const int Chop=8000;

        // Cost of climbing each half of the terrain cell, indexed by height gained.
        private static readonly int[] cardinal=
        {
            1000,1008,1015,1023,1031,1039,1046,1054,1062,1074,1086,1099,
            1111,1123,1135,1147,1160,1168,1177,1185,1194,1203,1211,1220,
            1228,1234,1240,1246,1251,1257,1263,1269,1274,1295,1316,1337,
            1358,1378,1399,1420,1441,1470,1498,1527,1556,1584,1613,1642,
            1670,1697,1724,1751,1778,1804,1831,1858,1885,1907,1928,1950,
            1972,1994,2016,2037,2059,2085,2111,2137,2163,2188,2214,2240,
            2266,2309,2352,2396,2439,2482,2525,2569,2612,2696,2780,2865,
            2949,3033,3117,3202,3286,3362,3437,3513,3589,3665,3741,3816,
            3892,4041,4189,4338,8972,9270,9567,9864,10161,10699,11237,11775,
            12313,12852,53559,55712,57865,64107,70350,76593,82836,89079,95321,101564,
            107807,118441,129076,139710,150344,160979,171613,182247,
        };
        private static readonly int[] diagonal=
        {
            1414,1425,1436,1447,1458,1469,1480,1491,1502,1519,1536,1554,
            1571,1588,1605,1623,1640,1652,1664,1676,1689,1701,1713,1725,
            1737,1745,1754,1762,1770,1778,1786,1794,1802,1832,1861,1891,
            1920,1949,1979,2008,2038,2078,2119,2159,2200,2241,2281,2322,
            2362,2400,2438,2476,2514,2552,2590,2628,2666,2696,2727,2758,
            2789,2820,2851,2881,2912,2949,2985,3022,3058,3095,3131,3168,
            3204,3266,3327,3388,3449,3510,3571,3633,3694,3813,3932,4051,
            4170,4290,4409,4528,4647,4754,4861,4968,5076,5183,5290,5397,
            5504,5714,5924,6134,12689,13109,13529,13949,14369,15131,15892,16653,
            17414,18175,75744,78788,81833,90661,99490,108319,117148,125976,134805,143634,
            152462,167502,182541,197580,212619,227658,242698,257737,
        };

        internal static int MinimumTrip(int dx,int dz) =>
            2000*Math.Max(dx,dz)+828*Math.Min(dx,dz);

        // Price the loaded walk back from the wood, in the opposite direction
        // to the search that expands from the worker.
        internal static int ReturnStep(IPlayfield world,int fromX,int fromZ,int stepX,int stepZ)
        {
            int size=world.Size;
            int x=GridRoutes.Wrap(fromX+stepX,size),z=GridRoutes.Wrap(fromZ+stepZ,size);
            int dx=-stepX,dz=-stepZ;
            int east=GridRoutes.Wrap(x+1,size), south=GridRoutes.Wrap(z+1,size);
            int a=world.GetHeight(x,z),b=world.GetHeight(east,z);
            int c=world.GetHeight(x,south),d=world.GetHeight(east,south);
            int nx=fromX,nz=fromZ;
            int ex=GridRoutes.Wrap(nx+1,size),sz=GridRoutes.Wrap(nz+1,size);
            int centre=Math.Max(a+d,b+c)/2;
            int next=Math.Max(world.GetHeight(nx,nz)+world.GetHeight(ex,sz),
                world.GetHeight(ex,nz)+world.GetHeight(nx,sz))/2;
            int edge,cross;
            bool corner=dx!=0 && dz!=0;
            if (corner)
            {
                edge=dz>0 ? dx>0 ? d : c : dx>0 ? b : a;
                cross=dx==dz ? Math.Abs(b-c) : Math.Abs(a-d);
            }
            else
            {
                int first=dx>0 ? b : dz>0 ? c : a;
                int second=dx>0 || dz>0 ? d : dx<0 ? c : b;
                edge=(first+second)/2;
                cross=Math.Abs(first-second);
            }
            var table=corner ? diagonal : cardinal;
            return table[Math.Min(127,Math.Max(0,edge-centre))]+
                table[Math.Min(127,Math.Max(0,next-edge))]+32*cross;
        }
    }
}
