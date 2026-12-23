using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        internal readonly List<(Transform root,Vector2 point,bool stone)> Posts=new();
    }

    public sealed partial class WorldLandscape
    {
        internal IReadOnlyList<(Transform root,Vector2 point,bool stone)> Posts => scenery.Posts;
    }

    internal sealed partial class WalkingSpace
    {
        // The occupied cell is a valid simulation waypoint. The foot path
        // through it should pass beside the trunk.
        // Read the actual scale and active flag so a felled tree or a buried
        // stone no longer causes a detour. The indices wrap like the terrain.
        private readonly int[] postGrid=new int[Size*Size];
        private struct Post
        {
            public Vector2 Centre;
            public Transform Root;
            public bool Stone,Pile;
            public int Next;
            public readonly bool Present=>Pile || Root.gameObject.activeSelf;
            public readonly float Clearance=>Pile?.346f:Stone?.478f:.175f+.168f*Root.localScale.x;
        }
        private Post[] posts;
        private void IndexPosts(WorldLandscape island)
        {
            System.Array.Clear(postGrid,0,postGrid.Length);
            var items=island.Posts;
            posts??=new Post[items.Count];
            int treeIndex=0;
            var wood=sim.WoodSources;
            for(int i=0;i<items.Count;i++)
            {
                var (root,p,stone)=items[i];
                // A sapling can come back in a neighbouring cell.
                if(!stone && treeIndex<wood.Count && !wood[treeIndex].IsLoose)
                {
                    var tree=wood[treeIndex++];
                    p=new Vector2(tree.X,tree.Z);
                }
                int cell=Cell(GridRoutes.Nearest(p.x,Size),GridRoutes.Nearest(p.y,Size));
                posts[i]=new Post { Root=root,Centre=p,Stone=stone,Next=postGrid[cell]-1 };
                postGrid[cell]=i+1;
            }
            int end=items.Count;
            // Reserve the landing spot while the carrier is on the way. This
            // also keeps a second arrival clear when two trips end together.
            for(int i=treeIndex;i<wood.Count;i++)
            {
                var item=wood[i];
                if(item.IsLoose && item.Wood>0 && item.Flight==null)
                    PlacePile(item.X,item.Z,ref end);
            }
            for(int i=0;i<sim.MyPeopleCount;i++)
            {
                var actor=sim.MyPeople[i];
                if(actor.ManualTimber && actor.WoodCarrying>0 && actor.SupplySite==null)
                    PlacePile(actor.TimberX,actor.TimberZ,ref end);
            }
        }

        private void PlacePile(int x,int z,ref int end)
        {
            int cell=Cell(x,z);
            if(postGrid[cell]!=0 && posts[postGrid[cell]-1].Pile)return;
            if(end>=posts.Length)System.Array.Resize(ref posts,Max(16,end*2));
            posts[end]=new Post { Pile=true,Centre=new Vector2(x,z),Next=postGrid[cell]-1 };
            postGrid[cell]=++end;
        }

        private static Vector2 Delta(ref Walker who,Vector2 centre) =>
            new(WorldMap.Near(who.Actor.X,centre.x)-centre.x,WorldMap.Near(who.Actor.Z,centre.y)-centre.y);

        private void PassPosts(ref Walker a)
        {
            if(a.Actor.InCombat || a.Actor.AtBuilding)return;
            var initial=a.Shift;
            Vector2 heading=a.Step.normalized;
            Vector2 normal=new(-heading.y,heading.x);
            for(int z=a.Z-1;z<=a.Z+1;z++)
            for(int x=a.X-1;x<=a.X+1;x++)
            for(int i=postGrid[Cell(x,z)]-1;i>=0;i=posts[i].Next)
            {
                ref var post=ref posts[i];
                var d=Delta(ref a,post.Centre);
                if(d.sqrMagnitude>1.37f || !post.Present)continue;
                a.NearPost=true;
                float radius=post.Clearance;
                if(!a.Mobile)
                {
                    // A destination can itself be a stone, or the tree the
                    // worker is about to fell. Stay on the arrival side.
                    if(d.sqrMagnitude>=radius*radius)continue;
                    var foot=d+a.Start;
                    if(foot.sqrMagnitude<.0001f)foot=d.sqrMagnitude>.0001f?d:Vector2.right;
                    a.Shift=Vector2.ClampMagnitude(foot.normalized*radius-d,.54f);
                    continue;
                }

                float along=Abs(Vector2.Dot(heading,d));
                float across=Vector2.Dot(normal,d+a.Start);
                if(along>radius*2.25f || Abs(across)>=radius+.18f)continue;
                // Start the lean a few paces early. The side is chosen by
                // the planted foot and retained as the body crosses centre.
                Vector2 side=across<-.001f?-normal:normal;
                float extent=radius*SmoothStep(1,0,along/(radius*2.25f));
                float lean=extent-Vector2.Dot(side,d+a.Shift);
                if(lean>0)a.Shift+=Min(.54f,lean)*side;
            }
            if(a.Shift==initial)return;
            a.Bypass=Vector2.ClampMagnitude(a.Shift,.54f);
            a.Shift=a.Bypass;
        }

        // Separating two walkers may return one to the centre of a stone.
        // Keep the correction tangent to the edge of that stone.
        private void ClearPosts(ref Walker a,ref Vector2 shift)
        {
            for(int z=a.Z-1;z<=a.Z+1;z++)
            for(int x=a.X-1;x<=a.X+1;x++)
            for(int i=postGrid[Cell(x,z)]-1;i>=0;i=posts[i].Next)
            {
                ref var post=ref posts[i];
                var d=Delta(ref a,post.Centre);
                var next=d+shift;
                if(next.sqrMagnitude>.25f || !post.Present)continue;
                float r=post.Clearance;
                if(next.sqrMagnitude>=r*r)continue;
                // Turning back across a post after stopping there can make
                // one straight interpolated step cut the corner. Use the
                // edge normal at the new foot position for the short arc.
                var outward=next.sqrMagnitude>.0025f?next:d+a.Bypass;
                shift=Vector2.ClampMagnitude(outward.normalized*r-d,.74f);
            }
        }
    }
}
