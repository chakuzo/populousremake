using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal static partial class GridRoutes
    {
        // A resumable eight-way A* on the torus. The indexed heap uses the same
        // (total cost, estimated remainder, cell index) order for every caller.
        internal sealed class Search
        {
            private struct Node
            {
                public int Cell, Total, Estimate;

                public bool Before(Node other) => Total != other.Total ? Total < other.Total :
                    Estimate != other.Estimate ? Estimate < other.Estimate : Cell < other.Cell;
            }

            internal int Size { get; }
            internal bool Finished { get; private set; }
            internal bool Found { get; private set; }
            private readonly int[] previous, cost, heapIndex;
            private readonly ushort[] seen;
            private ushort generation;
            private readonly Node[] heap;
            private int openCount, goal, goalX, goalZ;

            internal Search(int size)
            {
                Size = size;
                int cells = size * size;
                previous = new int[cells];
                cost = new int[cells];
                seen = new ushort[cells];
                heapIndex = new int[cells];
                heap = new Node[cells];
            }

            internal int RouteCost => Found ? cost[goal] : int.MaxValue;

            internal void Begin(int start, int destination)
            {
                goal = destination;
                goalX = goal % Size;
                goalZ = goal / Size;
                openCount = 0;
                Found = Finished = false;
                // Most orders visit a few cells. Do not clear a megabyte
                // of costs for every villager on a 512 by 512 map.
                if (generation == ushort.MaxValue)
                {
                    Array.Clear(seen, 0, seen.Length);
                    generation = 0;
                }
                generation++;
                previous[start] = -1;
                AddOrImprove(start, 0, Estimate(start % Size, start / Size, goalX, goalZ, Size));
            }

            internal void Advance(IPlayfield world, int budget, HashSet<int> reserved = null, Func<int,int,int,int,bool> canStep = null, Func<int,int,int> cardinalCost = null,
                Func<IPlayfield,int,int,int,int,int> priceEdge = null,int scale=1,int costLimit=int.MaxValue)
            {
                var walking=priceEdge==null && canStep==null && cardinalCost==null ? world as ICellNavigation : null;
                if (walking?.UsesCellHeights!=true) walking=null;
                while (!Finished && budget-- > 0)
                {
                    int current = Pop();
                    if (current == goal)
                    {
                        Found = Finished = true;
                        return;
                    }
                    int cx = current % Size, cz = current / Size;
                    var footing=walking?.WalkCell(cx,cz) ?? default;
                    for (int i = 0; i < StepX.Length; i++)
                    {
                        int nx = Wrap(cx + StepX[i], Size);
                        int nz = Wrap(cz + StepZ[i], Size);
                        int next = nz * Size + nx;
                        int stride=StepX[i] != 0 && StepZ[i] != 0 ? 14 : 10;
                        if (priceEdge!=null) stride=priceEdge(world,cx,cz,StepX[i],StepZ[i]);
                        else if (cardinalCost!=null) stride=stride*cardinalCost(nx,nz)/10;
                        else if (walking!=null) stride=footing.TravelCost(walking.WalkCell(nx,nz),StepHeading[i],stride);
                        int newCost=cost[current]+stride;
                        if (newCost >= (seen[next] == generation ? cost[next] : int.MaxValue)) continue;
                        if (reserved != null && reserved.Contains(next)) continue;
                        if (!(canStep?.Invoke(cx,cz,nx,nz) ?? CanTraverse(world,cx,cz,nx,nz))) continue;
                        int estimate=scale*Estimate(nx,nz,goalX,goalZ,Size);
                        if (newCost+estimate>=costLimit) continue;
                        previous[next] = current;
                        AddOrImprove(next,newCost,estimate);
                    }
                    Finished = openCount == 0;
                }
            }

            private void AddOrImprove(int cell, int newCost, int estimate)
            {
                int at = seen[cell] == generation ? heapIndex[cell] : -1;
                seen[cell] = generation;
                if (at < 0) at = openCount++;
                cost[cell] = newCost;
                var node = new Node { Cell = cell, Estimate = estimate, Total = newCost + estimate };
                // A cheaper path to an open cell can only move it towards the root.
                while (at > 0)
                {
                    int parent = (at - 1) / 2;
                    if (!node.Before(heap[parent])) break;
                    Put(at, heap[parent]);
                    at = parent;
                }
                Put(at, node);
            }

            private int Pop()
            {
                int result = heap[0].Cell;
                heapIndex[result] = -1;
                Node tail = heap[--openCount];
                if (openCount == 0) return result;
                int at = 0;
                for (int child = 1; child < openCount; child = at * 2 + 1)
                {
                    if (child + 1 < openCount && heap[child + 1].Before(heap[child])) child++;
                    if (!heap[child].Before(tail)) break;
                    Put(at, heap[child]);
                    at = child;
                }
                Put(at, tail);
                return result;
            }

            private void Put(int at, Node node)
            {
                heap[at] = node;
                heapIndex[node.Cell] = at;
            }

            internal List<int> BuildRoute()
            {
                if (!Found) return null;
                var route = new List<int>();
                for (int cell = goal; cell != -1; cell = previous[cell]) route.Add(cell);
                route.Reverse();
                return route;
            }

            // Count from the end to recover the exact prefix without allocating a full route.
            internal int CopyPrefix(bool leavingPlot, int[] steps)
            {
                if (!Found) return 0;
                int length = 0;
                for (int cell = goal; cell != -1; cell = previous[cell]) length++;
                int first = FirstStep(length, leavingPlot);
                int count = Math.Min(steps.Length, length - first);
                int index = length - 1 - first;
                for (int cell = goal; index >= 0; cell = previous[cell], index--)
                    if (index < count) steps[index] = cell;
                return count;
            }
        }

        internal static int FirstStep(int length, bool leavingPlot) => length > 1 && !leavingPlot ? 1 : 0;
    }
}
