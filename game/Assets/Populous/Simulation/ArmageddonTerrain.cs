using System;

namespace PopulousRemake
{
    internal static class ArmageddonTerrain
    {
        // The native arena is symmetric about the centre of the cast cell.
        // The first row/column begins half a cell from that centre.
        private static readonly int[,] arenaHeights =
        {
            {  50,  50,  50,  50,  50, 184, 379, 459, 408, 236,  50 },
            {  50,  50,  50,  50,  50, 225, 399, 459, 393, 212,  50 },
            {  50,  50,  50,  50,  50, 458, 590, 614, 520, 323,  60 },
            {  50,  50,  50,  50, 226, 380, 615, 592, 463, 247,  50 },
            {  50,  50,  50, 226, 380, 442, 455, 537, 372, 141,  50 },
            { 184, 225, 458, 380, 442, 455, 409, 283, 247,  50,  50 },
            { 379, 399, 590, 615, 455, 409, 283, 139,  50,  50,  50 },
            { 459, 459, 614, 592, 537, 283, 139,  50,  50,  50,  50 },
            { 408, 393, 520, 463, 372, 247,  50,  50,  50,  50,  50 },
            { 236, 212, 323, 247, 141,  50,  50,  50,  50,  50,  50 },
            {  50,  50,  60,  50,  50,  50,  50,  50,  50,  50,  50 },
        };

        // The outer rings cross some vertices more than once per turn. Each
        // character counts visits to that vertex (A = 10 and B = 11). Lowercase
        // a..k also exposes one unit of seabed on the first terrain step.
        private static readonly string[] visits =
        {
            "............122122221............",
            ".........1221.......122..........",
            "........21..12222322...22........",
            "......22..131.......222..21......",
            ".....11.221b223232232a121.21.....",
            "....21.21acacfeefdfebc3.22.12....",
            "...11.21bbcedaaaaaabdf32212.11...",
            "..12.21bafca1111111111decb12.2...",
            "..2.11bbeca111111111111cfbb11.2..",
            ".11.31bdca11111111111111ceb13.21.",
            ".2.2.3dca1111111111111111dc2.2.2.",
            ".2.211fa111111111111111111g212.2.",
            "11123cd11111111111111111114d32.1.",
            "1.2.2ea11111111111111111112e2.3.2",
            "2.2.3ea11111111111111111111g2.2.2",
            "2.2.2fa11111111111111111111g3.2.2",
            "2.2.2da11111111111111111111e2.2.2",
            "2.2.3fa11111111111111111111g3.2.2",
            "2.2.2fa11111111111111111111f2.2.2",
            "2.3.3db11111111111111111112f2.2.1",
            "11.22cd11111111111111111113d32111",
            ".2.213f11111111111111111117212.2.",
            ".2.2.2cd111111111111111114e3.2.2.",
            "..2.31beb1111111111111113eb13.11.",
            "..2.1122fc11111111111113fcb11.3..",
            "...2.3.32fd111111111114gcb12.2...",
            "...11.3.223f421111124643112.11...",
            "....21.22.3cdegekjffcd3.22.12....",
            ".....12.121a232344232a121.21.....",
            "......12..222.......222..21......",
            "........22...2324422...22........",
            "..........221.......122..........",
            "............122233321............",
        };

        internal static void RaiseHome(IPlayfield world,int cx,int cz)
        {
            int peak=Math.Min(1024,world.GetHeight(cx,cz)+32);
            for (int dz=-1;dz<=1;dz++)
            for (int dx=-1;dx<=1;dx++)
            {
                int x=GridRoutes.Wrap(cx+dx,world.Size),z=GridRoutes.Wrap(cz+dz,world.Size);
                int weight=dx==0 && dz==0 ? 1024 : dx==0 || dz==0 ? 724 : 454;
                int height=peak*weight/1024;
                if (height>world.GetHeight(x,z)) world.SetHeight(x,z,height);
            }
        }

        internal static bool Advance(IPlayfield world,int cx,int cz,int age)
        {
            if (age<65 || age>128) return false;
            int remaining=129-age;
            bool changed=false;
            for (int dz=-16;dz<=16;dz++)
            for (int dx=-16;dx<=16;dx++)
            {
                char code=visits[dz+16][dx+16];
                if (code=='.') continue;
                bool exposesSeabed=code>='a';
                int count=exposesSeabed ? code-'a'+1 : code>='A' ? code-'A'+10 : code-'0';
                int x=GridRoutes.Wrap(cx+dx,world.Size),z=GridRoutes.Wrap(cz+dz,world.Size);
                int ax=dx>0 ? dx-1 : -dx,az=dz>0 ? dz-1 : -dz;
                int target=ax<=10 && az<=10 ? arenaHeights[az,ax] : 50;
                int original=world.GetHeight(x,z);
                int height=original+(target-original)/remaining;
                for (int visit=1;visit<count;visit++) height+=(50-height)/remaining;
                if (age==65 && exposesSeabed && height==world.WaterHeight) height++;
                if (height==original) continue;
                world.SetHeight(x,z,height);
                changed=true;
            }
            if (changed)
            {
                for (int dz=-17;dz<=17;dz++)
                for (int dx=-17;dx<=17;dx++)
                    TerrainSurface.RefreshCoast(world,cx+dx,cz+dz);
            }
            return changed;
        }
    }
}
