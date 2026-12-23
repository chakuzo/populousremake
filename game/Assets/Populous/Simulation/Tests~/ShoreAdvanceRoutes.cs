using System;
using PopulousRemake;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal (bool forward,bool reverse) CheckAdvanceRoutes(SimUnit person,int x,int z) =>
            (CanReachCell(person,x,z),CanAdvanceTo(person,x,z));
    }
}

internal static partial class ShoreChecks
{
    private static void AdvanceRoutes()
    {
        var (game,field)=World(new ShoreRules(Roster(2,2)));
        var walker=game.Shaman;
        int mid=field.Size/2;
        int Wrap(int i)=>GridRoutes.Wrap(i,field.Size);
        // Two isolated patches separated by water across the map seam.
        // Keep the destination fixed while both land and obstacles change.
        for(int z=-14;z<=14;z++)
        for(int x=-14;x<=14;x++)
            field.SetHeight(Wrap(x),mid+z,Math.Abs(z)<=8 && Math.Abs(x)<=10 && Math.Abs(x)>2 ? 96:0);
        bool Test(int sx,int sz,int x=7,int z=0)
        {
            (walker.X,walker.Z)=(Wrap(sx),mid+sz);
            var (forward,reverse)=game.CheckAdvanceRoutes(walker,Wrap(x),mid+z);
            Check(forward==reverse,$"attack-move from {sx},{sz} to {x},{z} changed reachability");
            return forward;
        }
        void Bridge(int height)
        {
            for(int x=-2;x<=2;x++)
            for(int z=0;z<=1;z++)field.SetHeight(Wrap(x),mid+z,height);
        }
        Check(!Test(-6,0) && Test(4,1),"blocked crossing");
        Bridge(96);
        Check(Test(-6,0),"a bridge opened a route");
        field.Buildings.SetOccupied(0,mid,0,mid+2,true);
        Check(!Test(-6,0),"a building closed the crossing");
        Test(0,0);
        Test(5,0,0,0);
        field.Buildings.SetOccupied(0,mid,0,mid+2,false);
        Check(Test(-6,0),"a ruined building reopened the crossing");
        Bridge(0);
        Check(!Test(-6,0),"a submerged bridge closed the route");

        // Include one-way descents, blocked doors and repeated starts.
        var random=new Random(394);
        Bridge(96);
        for(int i=0;i<48;i++)
            field.SetHeight(Wrap(random.Next(-8,9)),mid+random.Next(-6,7),random.Next(2,7)*92);
        field.Buildings.SetOccupied(4,mid-2,6,mid-2,true);
        field.Buildings.SetOccupied(6,mid-2,8,mid-2,true);
        for(int x=-7;x<8;x+=2)
        for(int z=-6;z<=6;z+=3)
        for(int n=0;n<30;n++)Test(random.Next(-9,10),random.Next(-7,8),x,z);
        Console.WriteLine("Shared attack-move searches matched 1,200 single routes and live bridge and doorway edits.");
    }
}
