using System;
using System.Collections.Generic;
using System.Linq;

namespace PopulousRemake
{
    internal enum FollowerAction { Walk, Patrol, Settlement, Opponent, Building, Timber, Worship, Board, Escort, Build, Dismantle, Advance }

    // Keep the target itself while orders are running. Removing a tree or hut shifts
    // its roster index; it must never redirect a later command onto its neighbour.
    internal readonly struct FollowerCommand
    {
        internal readonly FollowerAction Action;
        internal readonly int X, Z;
        internal readonly object Target;

        internal FollowerCommand(FollowerAction action, int x=0, int z=0, object target=null)
        {
            Action=action; X=x; Z=z; Target=target;
        }

        internal static FollowerCommand AtSettlement(DwellingSite site) =>
            new FollowerCommand(site.Dismantling ? FollowerAction.Dismantle : site.Complete ? FollowerAction.Settlement : FollowerAction.Build,
                target:site);

        internal bool Guard => Action==FollowerAction.Patrol ||
            Action==FollowerAction.Settlement && Target is DwellingSite post && post.IsGuardPost;
    }

    internal sealed class FollowerCommandList
    {
        internal const int Capacity=8;
        internal readonly FollowerCommand[] Steps;
        internal int Index;
        internal FollowerCommand Current => Steps[Index];
        internal bool Patrol => PatrolAt(Index);
        internal bool CanRelease => Current.Guard && EndOfGuardRun(Index)<Steps.Length;

        internal readonly bool Gather;
        internal FollowerCommandList(FollowerCommand[] steps,bool gather) { Steps=steps; Gather=gather; }

        internal int StartOfGuardRun(int index)
        {
            while (index>0 && Steps[index-1].Guard) index--;
            return index;
        }

        internal int EndOfGuardRun(int index)
        {
            while (index<Steps.Length && Steps[index].Guard) index++;
            return index;
        }

        internal bool PatrolAt(int index) => Steps[index].Guard && EndOfGuardRun(index)-StartOfGuardRun(index)>1;
    }

    public sealed partial class SimUnit
    {
        internal FollowerCommandList CommandList;
        internal FollowerCommandList AfterFight;
        internal Tribe AfterFightOwner;
    }

    public sealed partial class IslandSimulation
    {
        internal bool CanWaitForFight(SimUnit person) => OnShores && !ArmageddonActive && !SkirmishEnded &&
            person is {IsAlive:true,IsDrowning:false,Imprisoned:false,ListeningTo:null,Boat:null} &&
            person.Tribe==Commander && (BoundToFight(person) || person.InCombat && person.AttackTarget!=null) && InRoster(person);

        // Ground clicks received during a duel must not call ClearCurrentOrder
        // or end a swing. Replace the pending route, or extend it with Shift.
        private bool WaitForFight(SimUnit person,FollowerCommand[] steps,bool append,bool gather)
        {
            var prior=append ? person.AfterFight?.Steps : null;
            if(steps.Length==0 || (prior?.Length??0)+steps.Length>FollowerCommandList.Capacity)return false;
            foreach(var step in steps)
            {
                int x=step.X,z=step.Z;
                if(step.Action is not (FollowerAction.Walk or FollowerAction.Advance) || !TryMoveCell(ref x,ref z))return false;
            }
            person.AfterFightOwner=person.Tribe;
            person.AfterFight=new FollowerCommandList(prior==null ? steps : prior.Concat(steps).ToArray(),gather);
            person.HoldingGround=false;
            person.CommandList=null;
            person.InterruptedMarch=null;
            return true;
        }

        private void ResumeAfterFight(SimUnit person)
        {
            if(person.AfterFight is not {} plan)return;
            if(!person.IsAlive || person.IsDrowning || person.Tribe!=person.AfterFightOwner || ArmageddonActive || SkirmishEnded)
            {
                person.AfterFight=null;
                return;
            }
            if(person.InCombat || person.GroundShoved || person.IsAirborne || person.IsPanicking || Casting(person) ||
                person.TribalFight!=null || person.IsInsideHut)return;
            using var actor=As(person.Tribe);
            if(!CanCommandUnit(person))return;
            person.AfterFight=null;
            StartNextCommand(person,plan,0);
        }

        private bool BeginCommandList(SimUnit person,FollowerCommand[] steps,bool gather)
        {
            if(CanWaitForFight(person))return WaitForFight(person,steps,false,gather);
            if (!IsFourTribeMatch || ArmageddonActive || !CanCommandUnit(person) || steps.Length==0 || steps.Length>FollowerCommandList.Capacity)
                return false;
            return StartNextCommand(person,new FollowerCommandList(steps,gather),0);
        }

        private bool AppendCommandList(SimUnit person,FollowerCommand[] additional,bool gather)
        {
            if(CanWaitForFight(person))return WaitForFight(person,additional,true,gather);
            var current=person?.CommandList;
            if (current==null) return BeginCommandList(person,additional,gather);
            if (ArmageddonActive || !CanCommandUnit(person) || current.Steps.Length+additional.Length>FollowerCommandList.Capacity) return false;
            var extended=new FollowerCommandList(current.Steps.Concat(additional).ToArray(),gather) { Index=current.Index };
            if (extended.Patrol!=current.Patrol)
                return StartNextCommand(person,extended,extended.Index);
            person.CommandList=extended;
            return true;
        }

        // Infer the task once, on the turn the second order was issued. These
        // are object references like any other list, so an index being recycled
        // while the person is busy cannot redirect a later order.
        private FollowerCommand? UnfinishedTask(SimUnit person)
        {
            if(person.GuardStation is {IsGuardPost:true} post)return FollowerCommand.AtSettlement(post);
            if(person.BoardingBoat!=null)return new FollowerCommand(FollowerAction.Board,target:person.BoardingBoat);
            if(AngelHead?.HasOrder(person)==true)return new FollowerCommand(FollowerAction.Worship,(int)WorshipSite.Angel);
            if(VolcanoHead?.HasOrder(person)==true)return new FollowerCommand(FollowerAction.Worship,(int)WorshipSite.Volcano);
            if(FirestormHead?.HasOrder(person)==true)return new FollowerCommand(FollowerAction.Worship,(int)WorshipSite.Firestorm);
            if(Head?.HasOrder(person)==true)return new FollowerCommand(FollowerAction.Worship,(int)WorshipSite.LandBridge);
            if(LightningHead?.HasOrder(person)==true)return new FollowerCommand(FollowerAction.Worship,(int)WorshipSite.Lightning);
            if(Vault?.HasOrder(person)==true)return new FollowerCommand(FollowerAction.Worship,(int)WorshipSite.Vault);
            var wall=person.VoyageBuilding ?? person.SabotageTarget ?? person.BuildingTarget;
            if(wall!=null)return new FollowerCommand(FollowerAction.Building,target:wall);
            var enemy=person.VoyageTarget ?? person.InterrogateTarget ?? person.AttackTarget;
            if(enemy!=null && enemy.IsAlive)return new FollowerCommand(FollowerAction.Opponent,target:enemy);
            if(OnShores && person.Boat is {} ship && ship.Landing.Contains(person))
                return new FollowerCommand(FollowerAction.Walk,ship.InlandX,ship.InlandZ);
            if(person.ArsonWood!=null)return new FollowerCommand(FollowerAction.Timber,target:person.ArsonWood);
            if(person.ManualTimber && person.Source!=null && person.WoodCarrying==0)
                return new FollowerCommand(FollowerAction.Timber,target:person.Source);
            if(person.HutOrder!=null && !person.Sheltered)
                foreach(var site in dwellings)
                    if(site.Construction==person.HutOrder)return FollowerCommand.AtSettlement(site);
            if(person.WalkingToPlayerDestination && person.HasDestination)
                return new FollowerCommand(FollowerAction.Walk,person.GoalX,person.GoalZ);
            return null;
        }

        private bool QueueAfterCurrent(SimUnit person,FollowerCommand next)
        {
            if(CanWaitForFight(person))return WaitForFight(person,new[]{next},true,true);
            if(!IsFourTribeMatch || ArmageddonActive || SkirmishEnded || !CanCommandUnit(person))return false;
            var list=person.CommandList;
            if(list==null)
            {
                var task=UnfinishedTask(person);
                if(!task.HasValue || FollowerCommandFinished(person,task.Value))
                    return BeginCommandList(person,new[]{next},true);
                var pair=new FollowerCommandList(new[]{task.Value,next},true);
                if (pair.Patrol) return StartNextCommand(person,pair,0);
                person.CommandList=pair;
                return true;
            }
            // Completed legs no longer use capacity. A patrol still needs all
            // its earlier posts to close the circuit on the next lap.
            int start=list.Current.Guard ? list.StartOfGuardRun(list.Index) : list.Index;
            if(list.Steps.Length-start>=FollowerCommandList.Capacity)return false;
            if(start>0)
            {
                var tail=list.Steps.Skip(start).ToArray();
                person.CommandList=new FollowerCommandList(tail,list.Gather) { Index=list.Index-start };
            }
            if(AppendCommandList(person,new[]{next},true))return true;
            person.CommandList=list;
            return false;
        }

        private bool StartNextCommand(SimUnit person,FollowerCommandList list,int next,bool cycle=false)
        {
            int first=cycle ? list.StartOfGuardRun(list.Index) : 0;
            int end=cycle ? list.EndOfGuardRun(list.Index) : list.Steps.Length;
            for (int tried=0; tried<end-first; tried++,next++)
            {
                if (next>=end)
                {
                    if (!cycle) break;
                    next=first;
                }
                var step=list.Steps[next];
                if (!StartFollowerCommand(person,step,list.PatrolAt(next),list.Gather)) continue;
                person.HoldingGround=false;
                list.Index=next;
                person.CommandList=list;
                return true;
            }
            if (cycle && end<list.Steps.Length) return StartNextCommand(person,list,end);
            if (person.CommandList==list) person.CommandList=null;
            return false;
        }

        private bool StartFollowerCommand(SimUnit person,FollowerCommand step,bool patrolling,bool gather)
        {
            switch (step.Action)
            {
                case FollowerAction.Advance:
                    return BeginAdvance(person,step.X,step.Z);
                case FollowerAction.Walk:
                    return gather ? OrderGatheringMove(person,step.X,step.Z) : OrderMove(person,step.X,step.Z);
                case FollowerAction.Patrol:
                    if (!OrderMove(person,step.X,step.Z)) return false;
                    person.GuardPatrolTurn=TickNumber+48;
                    person.GuardPatrolStep=0;
                    return true;
                case FollowerAction.Settlement:
                    var site=(DwellingSite)step.Target;
                    if (!dwellings.Contains(site)) return false;
                    if (patrolling) return OrderMove(person,site.X,site.Z);
                    return OrderEnterDwelling(person,site);
                case FollowerAction.Build:
                    return OrderBuild(person,(DwellingSite)step.Target);
                case FollowerAction.Dismantle:
                    return OrderDismantle(person,(DwellingSite)step.Target);
                case FollowerAction.Opponent:
                    return OrderAttack(person,(SimUnit)step.Target);
                case FollowerAction.Building:
                    return BeginBuildingAttack(person,(DakiniBuilding)step.Target,areaOrder:true);
                case FollowerAction.Timber:
                    var timber=(WoodSource)step.Target;
                    return person.Role==UnitRole.Spy ? OrderBurnTimber(person,timber) : OrderGatherWood(person,timber);
                case FollowerAction.Worship:
                    return OrderWorship(person,(WorshipSite)step.X);
                case FollowerAction.Board:
                    return OrderBoard(person,(SimBoat)step.Target);
                case FollowerAction.Escort:
                    return OrderGuardShaman(person,Leader);
                default: return false;
            }
        }

        private void AdvanceCommandList(SimUnit person)
        {
            var list=person.CommandList;
            if (list==null) return;
            if (!person.IsAlive || person.Tribe!=Commander || SkirmishEnded || ArmageddonActive)
            {
                person.CommandList=null;
                return;
            }
            if (person.SermonStart>=0 && (list.Patrol || HasSermonAudience(person)) || person.InterruptedMarch.HasValue || person.IsAirborne || person.GroundShoved || person.OrderSuspended || person.InCombat || person.IsDrowning || person.DepartingSchool!=null ||
                Casting(person)) return;
            var step=list.Current;
            if (list.Patrol)
            {
                var post=step.Target as DwellingSite;
                bool removed=post!=null && !dwellings.Contains(post);
                if (!removed)
                {
                    if (person.HasAttackOrder) return;
                    if (person.Role!=UnitRole.Preacher && person.Role!=UnitRole.Shaman && person.Boat==null &&
                        !(OnShores && person.Role==UnitRole.Firewarrior))
                    {
                        var target=SentryTarget(person,3.5f);
                        if (target!=null && Reachable(person,target) && OrderTribalAttack(person,target)) return;
                    }
                    int x=post?.X??step.X, z=post?.Z??step.Z;
                    if (CellDistance(person.X,person.Z,x,z)>=1f)
                    {
                        if (!person.HasDestination) SetMoveGoal(person,x,z);
                        return;
                    }
                }
            }
            else if (!FollowerCommandFinished(person,step)) return;
            StartNextCommand(person,list,list.Index+1,list.Patrol);
        }

        private bool FollowerCommandFinished(SimUnit person,FollowerCommand step)
        {
            switch (step.Action)
            {
                case FollowerAction.Advance:
                    if(person.Boat is {} hull)return !hull.Landing.Contains(person);
                    return !person.HasAttackOrder && !person.HasPreachOrder && person.SermonStart<0 &&
                        (!person.HasDestination || CellDistance(person.X,person.Z,step.X,step.Z)<1);
                case FollowerAction.Walk:
                    if (person.BoardingBoat!=null) return false;
                    if(OnShores && person.Boat is {} vessel && vessel.Landing.Contains(person))return false;
                    if (person.Boat!=null) return CellDistance(person.X,person.Z,step.X,step.Z)<1;
                    return !person.HasDestination || CellDistance(person.X,person.Z,step.X,step.Z)<1;
                case FollowerAction.Patrol:
                    return false;
                case FollowerAction.Settlement:
                    var site=(DwellingSite)step.Target;
                    if (!dwellings.Contains(site)) return true;
                    if (site.IsGuardPost) return false;
                    if (person.HutOrder!=site.Construction) return true;
                    return person.Sheltered || site.Complete && person.WorkAction==HutWorkAction.None;
                case FollowerAction.Build:
                case FollowerAction.Dismantle:
                    var building=(DwellingSite)step.Target;
                    return !dwellings.Contains(building) || person.HutOrder!=building.Construction ||
                        (step.Action==FollowerAction.Build ? building.Complete && !building.Construction.Workers.Contains(person) : !building.Dismantling);
                case FollowerAction.Opponent:
                    var enemy=(SimUnit)step.Target;
                    if (person.Role==UnitRole.Spy && person.DisguiseReady>=0) return false;
                    // A passenger attacks in two stages. The pursuit belongs to
                    // the voyage until the rider can fight from dry ground.
                    return !enemy.IsAlive || Allied(enemy.Tribe,person.Tribe) ||
                        !person.HasAttackOrder && !person.HasPreachOrder && person.InterrogateTarget==null &&
                        person.VoyageTarget!=enemy;
                case FollowerAction.Building:
                    return !KnownAssaultTarget((DakiniBuilding)step.Target) ||
                        !person.HasAttackOrder && person.SabotageTarget==null && !person.HasPreachOrder && person.VoyageBuilding!=step.Target;
                case FollowerAction.Timber:
                    return person.Role==UnitRole.Spy ? person.ArsonWood==null : !person.ManualTimber || person.WoodCarrying>0;
                case FollowerAction.Worship:
                    return !HasWorshipOrder(person);
                case FollowerAction.Board:
                    return person.BoardingBoat==null;
                case FollowerAction.Escort:
                    return person.GuardedShaman==null;
                default: return true;
            }
        }

        private int ReleaseWaitingGuards()
        {
            int count=0;
            void Release(SimUnit person)
            {
                var list=person.CommandList;
                if (list?.CanRelease!=true || !CanCommandUnit(person)) return;
                if (!StartNextCommand(person,list,list.EndOfGuardRun(list.Index)))
                {
                    person.GuardStation=null;
                    person.Stop();
                }
                count++;
            }
            Release(Leader);
            foreach (var person in Followers) Release(person);
            return count;
        }
    }
}
