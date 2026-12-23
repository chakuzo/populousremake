using System;
using System.Collections.Generic;
using System.IO;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal sealed partial class PlayerOrders
        {
            internal int CommandArgument(FollowerCommand step) => step.Action switch
            {
                FollowerAction.Settlement or FollowerAction.Build or FollowerAction.Dismantle => sim.dwellings.IndexOf((DwellingSite)step.Target),
                FollowerAction.Opponent => UnitId((SimUnit)step.Target),
                FollowerAction.Building => sim.WallOrderId((DakiniBuilding)step.Target),
                FollowerAction.Timber => sim.woodSources.IndexOf((WoodSource)step.Target),
                FollowerAction.Board => sim.boats.IndexOf((SimBoat)step.Target),
                _ => step.X
            };

            internal bool IssueCommandList(SimUnit person,IReadOnlyList<FollowerCommand> commands,bool append=false)
            {
                if (commands.Count==0 || commands.Count>FollowerCommandList.Capacity ||
                    !sim.CanCommandUnit(person) && !sim.CanWaitForFight(person))
                    return false;
                var steps=new List<FollowerCommand>(commands.Count);
                var arguments=new List<int>(1+commands.Count*3){UnitId(person)};
                foreach (var step in commands)
                {
                    int target=CommandArgument(step);
                    if (step.Action==FollowerAction.Opponent ? target==-1 || !sim.OnShores && target>=0 : target<0) continue;
                    steps.Add(step);
                    arguments.Add((int)step.Action); arguments.Add(target); arguments.Add(step.Z);
                }
                if (steps.Count==0) return false;
                if(Submit!=null)return Send(append ? InfernoOrder.AppendGatheringCommands : InfernoOrder.GatheringCommands,arguments.ToArray());
                var accepted=steps.ToArray();
                if (!(append ? sim.AppendCommandList(person,accepted,true) : sim.BeginCommandList(person,accepted,true))) return false;
                Journal?.Add(new JournalOrder(sim.TickNumber,append ? InfernoOrder.AppendGatheringCommands : InfernoOrder.GatheringCommands,arguments.ToArray()));
                return true;
            }

            // Shift on a later click adopts the work already in flight. The
            // same command in a saved match must not restart a walk, worship
            // timer or engagement when restoring the list.
            internal bool QueueAfterCurrent(SimUnit person,FollowerCommand step)
            {
                if(!sim.CanCommandUnit(person) && !sim.CanWaitForFight(person))return false;
                int target=CommandArgument(step);
                if(step.Action==FollowerAction.Opponent ? target==-1 || !sim.OnShores && target>=0 : target<0)return false;
                if(Submit!=null)return Send(InfernoOrder.FollowUp,UnitId(person),(int)step.Action,target,step.Z);
                if(!sim.QueueAfterCurrent(person,step))return false;
                Journal?.Add(new JournalOrder(sim.TickNumber,InfernoOrder.FollowUp,UnitId(person),(int)step.Action,target,step.Z));
                return true;
            }

            internal int ReleaseWaiters()
            {
                if(Submit!=null)return Send(InfernoOrder.ReleaseWaiters) ? 1 : 0;
                int count=sim.ReleaseWaitingGuards();
                if (count>0) Journal?.Add(new JournalOrder(sim.TickNumber,InfernoOrder.ReleaseWaiters,count));
                return count;
            }

            private bool ReplayCommandList(int[] arguments,bool append,bool gather=false,bool followUp=false)
            {
                var steps=new FollowerCommand[(arguments.Length-1)/3];
                for (int i=0; i<steps.Length; i++)
                {
                    int offset=1+i*3, value=arguments[offset+1], z=arguments[offset+2];
                    var action=(FollowerAction)arguments[offset];
                    object target=action switch
                    {
                        FollowerAction.Settlement or FollowerAction.Build or FollowerAction.Dismantle => sim.dwellings[value],
                        FollowerAction.Opponent when value < -1 || sim.OnShores && value>=0 => Unit(value),
                        FollowerAction.Building => sim.WallFromOrder(value),
                        FollowerAction.Timber => sim.woodSources[value],
                        FollowerAction.Board => sim.boats[value],
                        FollowerAction.Walk or FollowerAction.Patrol or FollowerAction.Advance when (uint)value<sim.world.Size && (uint)z<sim.world.Size => null,
                        FollowerAction.Escort when value==0 && z==0 => null,
                        FollowerAction.Worship when Enum.IsDefined(typeof(WorshipSite),value) => null,
                        _=>throw new InvalidDataException("Invalid follower command target.")
                    };
                    steps[i]=new FollowerCommand(action,target==null ? value : 0,z,target);
                }
                var person=Unit(arguments[0]);
                if(followUp)return steps.Length==1 && sim.QueueAfterCurrent(person,steps[0]);
                return append ? sim.AppendCommandList(person,steps,gather) : sim.BeginCommandList(person,steps,gather);
            }

            private void ReplacePreviousList(InfernoOrder kind,int[] arguments)
            {
                switch (kind)
                {
                    case InfernoOrder.GatheringMove: case InfernoOrder.Move: case InfernoOrder.Preach: case InfernoOrder.Stop:
                    case InfernoOrder.Attack: case InfernoOrder.AttackBuilding: case InfernoOrder.Worship:
                    case InfernoOrder.Build: case InfernoOrder.Enter: case InfernoOrder.Train:
                    case InfernoOrder.ExitTower: case InfernoOrder.Gather: case InfernoOrder.BurnTimber:
                    case InfernoOrder.Escort: case InfernoOrder.Board: case InfernoOrder.Sabotage:
                    case InfernoOrder.Interrogate: case InfernoOrder.Dismantle: case InfernoOrder.SendNearest:
                    case InfernoOrder.HutBuild: case InfernoOrder.HutTrain:
                        var recipient=Unit(arguments[0]);
                        recipient.HoldingGround=false;
                        recipient.CommandList=null;
                        break;
                }
            }
        }
    }
}
