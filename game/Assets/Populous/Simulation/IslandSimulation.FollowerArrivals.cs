using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    // Final idle offsets from ordinary EE move orders to an empty cell on Inferno.
    internal sealed class StandingCell
    {
        internal const int Capacity=6;
        private static readonly (int x,int z)[][] offsets =
        {
            Array.Empty<(int,int)>(),
            new[]{(0,0)},
            new[]{(0,80),(0,-80)},
            new[]{(0,100),(86,-50),(-87,-51)},
            new[]{(0,120),(120,0),(0,-120),(-120,0)},
            new[]{(0,130),(123,40),(76,-105),(-76,-106),(-124,39)},
            new[]{(0,140),(121,70),(121,-70),(0,-140),(-121,-71),(-122,69)}
        };

        private readonly Dictionary<int,StandingCell> occupied;
        private readonly List<SimUnit> people=new List<SimUnit>(Capacity);
        internal readonly int Cell;
        private readonly int x,z;
        internal int Count => people.Count;
        internal int Slot(SimUnit person) => people.IndexOf(person);
        internal StandingCell(Dictionary<int,StandingCell> occupied,int cell,int size)
        {
            this.occupied=occupied; Cell=cell; x=cell%size; z=cell/size;
        }

        internal void Join(SimUnit person)
        {
            people.Add(person);
            person.Standing=this;
            Reposition();
        }

        internal void Leave(SimUnit person)
        {
            person.Standing=null;
            person.SteppingIntoPlace=false;
            people.Remove(person);
            if (people.Count==0) occupied.Remove(Cell);
            else Reposition();
        }

        private void Reposition()
        {
            var pattern=offsets[people.Count];
            for(int i=0;i<people.Count;i++)
            {
                var person=people[i];
                person.StandingX=x+pattern[i].x/512f;
                person.StandingZ=z+pattern[i].z/512f;
                person.SteppingIntoPlace=person.X!=person.StandingX || person.Z!=person.StandingZ;
            }
        }
    }

    public sealed partial class SimUnit
    {
        internal int ArrivalCell=-1;
        internal StandingCell Standing;
        internal bool SteppingIntoPlace;
        internal float StandingX,StandingZ;

        internal void LeaveStandingCell()
        {
            ArrivalCell=-1;
            Standing?.Leave(this);
        }

        internal void StepIntoPlace(IPlayfield world)
        {
            float dx=GridRoutes.Delta(X,StandingX,world.Size), dz=GridRoutes.Delta(Z,StandingZ,world.Size);
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if (distance>0)
            {
                FacingX=dx/distance; FacingZ=dz/distance;
            }
            float speed=WalkingStep(world,Role);
            if (distance<=speed)
            {
                X=GridRoutes.Wrap(StandingX,world.Size); Z=GridRoutes.Wrap(StandingZ,world.Size);
                SteppingIntoPlace=false;
            }
            else
            {
                X=GridRoutes.Wrap(X+speed*FacingX,world.Size);
                Z=GridRoutes.Wrap(Z+speed*FacingZ,world.Size);
            }
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly Dictionary<int,StandingCell> standingCells=new Dictionary<int,StandingCell>();

        private bool OrderGatheringMove(SimUnit person,int x,int z)
        {
            if(CanWaitForFight(person))return WaitForFight(person,new[]{new FollowerCommand(FollowerAction.Walk,x,z)},false,true);
            if (!OrderMove(person,x,z)) return false;
            if (person.Role==UnitRole.Shaman || person.Boat!=null || person.BoardingBoat!=null || person.ManualTimber) return true;
            if (TryResolveRallyCell(x,z,out var goal)) person.ArrivalCell=goal.z*world.Size+goal.x;
            return true;
        }

        private void AdvanceFollowerArrival(SimUnit person)
        {
            if (person.ArrivalCell<0 && !person.SteppingIntoPlace) return;
            if (person.IsGhost && TickNumber<=person.GhostBornTurn+1) return;
            if (person.HasDestination) return;
            if (person.InCombat || person.IsAirborne || person.GroundShoved || person.IsDrowning ||
                person.Boat!=null || person.IsInsideHut || person.GroundBurnUntil>=TickNumber)
            {
                person.LeaveStandingCell();
                return;
            }
            if (person.ArrivalCell>=0)
            {
                int cell=person.ArrivalCell, size=world.Size;
                person.ArrivalCell=-1;
                if (GridRoutes.Nearest(person.X,size)!=cell%size || GridRoutes.Nearest(person.Z,size)!=cell/size) return;
                if (!standingCells.TryGetValue(cell,out var group))
                {
                    group=new StandingCell(standingCells,cell,size);
                    standingCells.Add(cell,group);
                }
                if (group.Count==StandingCell.Capacity)
                {
                    // Stay on connected land. Incoming walkers can reach the same
                    // neighbour on different turns, so check its occupancy on arrival.
                    int spare=FindStandingRoom(cell);
                    if (spare!=cell)
                    {
                        SetMoveGoal(person,spare%size,spare/size);
                        person.ArrivalCell=spare;
                        person.WalkingToPlayerDestination=person.HasDestination;
                    }
                    return;
                }
                group.Join(person);
            }
            if (person.SteppingIntoPlace) person.StepIntoPlace(world);
        }

        private int FindStandingRoom(int origin)
        {
            var seen=new HashSet<int>{origin};
            var search=new Queue<int>();
            search.Enqueue(origin);
            int size=world.Size;
            while(search.Count>0)
            {
                int cell=search.Dequeue(), x=cell%size,z=cell/size;
                foreach(var step in GroupMoveSteps)
                {
                    int nx=GridRoutes.Wrap(x+step.x,size), nz=GridRoutes.Wrap(z+step.z,size);
                    int candidate=nz*size+nx;
                    if (seen.Contains(candidate) || !GridRoutes.CanTraverse(world,x,z,nx,nz) ||
                        !GridRoutes.CanTraverse(world,nx,nz,x,z)) continue;
                    if (!standingCells.TryGetValue(candidate,out var crowd) || crowd.Count<StandingCell.Capacity) return candidate;
                    seen.Add(candidate);
                    search.Enqueue(candidate);
                }
            }
            return origin;
        }
    }
}
