using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal Tribe DisguiseTribe, IntendedDisguise;
        internal const int MaskDuration = 12;
        internal int DisguiseReady = -1;
        internal UnitRole DisguiseRole=UnitRole.Spy, IntendedRole=UnitRole.Spy;
        internal bool IsDisguised => Role==UnitRole.Spy && DisguiseTribe!=Tribe;
        internal int MaskTurn = -1;
        internal DakiniBuilding SabotageTarget;
        internal int SabotageArrival = -1;
        internal SimUnit InterrogateTarget;
        internal int InterrogateArrival = -1;
        internal Tribe DisplayTribe => Role == UnitRole.Spy ? DisguiseTribe : Tribe;
        internal UnitRole DisplayRole(Tribe viewer) => Role==UnitRole.Spy ? DisguiseRole : Role;
        internal int SpyDraw(int turn)
        {
            if (ArsonWood!=null && ArsonStart>=0 && turn-ArsonStart<24) return 136;
            if (SabotageArrival<0 || SabotageTarget==null) return -1;
            int age=turn-SabotageArrival;
            return age>=11 && age<35 ? 136 : -1;
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<(DakiniBuilding target,int arrival,Tribe owner)> sabotageFires = new List<(DakiniBuilding,int,Tribe)>();
        internal event Action<SimUnit> SpyLitFire;

        internal bool OrderDisguise(SimUnit spy,Tribe disguise)
        {
            if (!IsFourTribeMatch || SkirmishEnded || spy?.Role!=UnitRole.Spy || spy.IsGhost || !InRoster(spy) || !CanAttend(spy) ||
                !ActiveTribe(disguise)) return false;
            if (CommittedToEncounter(spy)) return false;
            return PutOnMask(spy,disguise,disguise==spy.Tribe ? UnitRole.Spy : UnitRole.Brave);
        }

        private bool CopyFollower(SimUnit spy,SimUnit model)
        {
            if (!IsFourTribeMatch || spy==model || model.Role==UnitRole.Shaman || model.IsInsideHut ||
                !InRoster(model) || !CanAttend(spy) || spy.Boat!=null) return false;
            var role=model.DisplayRole(spy.Tribe);
            if (!Preachable(model) && role!=UnitRole.Preacher) return false;
            ClearCurrentOrder(spy);
            spy.Stop();
            Face(spy,model.X,model.Z);
            return PutOnMask(spy,model.DisplayTribe,role);
        }

        private bool PutOnMask(SimUnit spy,Tribe colour,UnitRole role)
        {
            spy.IntendedDisguise=colour;
            spy.IntendedRole=role;
            spy.DisguiseReady=TickNumber+SimUnit.MaskDuration;
            return true;
        }

        internal bool UnmaskSpy(SimUnit spy)
        {
            if (spy?.Role!=UnitRole.Spy || spy.IsGhost || !spy.IsAlive || !InRoster(spy)) return false;
            bool changed=spy.DisguiseReady>=0 || spy.DisguiseTribe!=spy.Tribe || spy.DisguiseRole!=UnitRole.Spy;
            spy.DisguiseTribe=spy.IntendedDisguise=spy.Tribe;
            spy.DisguiseRole=spy.IntendedRole=UnitRole.Spy;
            if (changed) spy.MaskTurn=TickNumber;
            spy.DisguiseReady=-1;
            return changed;
        }

        internal bool ExposeEnemySpy(SimUnit suspect)
        {
            if (!IsFourTribeMatch || SkirmishEnded || suspect == null || Allied(suspect.Tribe,Commander) || OnShores && suspect.DisplayTribe!=Commander ||
                suspect.DisplayTribe == suspect.Tribe || suspect.IsInsideHut || suspect.IsInvisible)
                return false;
            return UnmaskSpy(suspect);
        }

        internal bool OrderSabotage(SimUnit spy,DakiniBuilding target)
        {
            if (!IsFourTribeMatch || SkirmishEnded || spy?.Role!=UnitRole.Spy || spy.IsGhost || !CanAttend(spy) ||
                !InRoster(spy) || target==null || target.Destroyed || Allied(target.Owner,spy.Tribe) ||
                target.IsMarkedPlan || !KnownAssaultTarget(target)) return false;
            if (CommittedToEncounter(spy)) return false;
            if (spy.SabotageTarget==target) return true;
            ClearCurrentOrder(spy);
            spy.SabotageTarget=target;
            SetMoveGoal(spy,target.EntranceX,target.EntranceZ);
            return true;
        }

        internal bool OrderInterrogate(SimUnit inspector,SimUnit suspect)
        {
            if (!IsFourTribeMatch || SkirmishEnded || inspector?.Role!=UnitRole.Spy || inspector.IsGhost || suspect?.Role!=UnitRole.Spy ||
                !CanAttend(inspector) || CommittedToEncounter(inspector) || !suspect.IsAlive || suspect.IsInsideHut || Allied(inspector.Tribe,suspect.Tribe) ||
                !InRoster(inspector) || !InRoster(suspect) || suspect.DisguiseTribe!=inspector.Tribe) return false;
            if (inspector.InterrogateTarget==suspect) return true;
            ClearCurrentOrder(inspector);
            inspector.InterrogateTarget=suspect;
            return true;
        }

        private static void CancelSabotage(SimUnit spy)
        {
            spy.ArsonWood=null;
            spy.ArsonStart=-1;
            spy.SabotageTarget=null;
            spy.SabotageArrival=-1;
            spy.InterrogateTarget=null;
            spy.InterrogateArrival=-1;
        }

        private void AdvanceSpies()
        {
            for (int i=sabotageFires.Count-1; i>=0; i--)
            {
                var fire=sabotageFires[i];
                if (TickNumber<fire.arrival) continue;
                IgniteRoof(fire.target,RoofFireSource.Spy,fire.owner);
                sabotageFires.RemoveAt(i);
            }
            foreach (var unit in braves) if (unit.Role==UnitRole.Spy) AdvanceSpy(unit);
            foreach (var unit in enemies) if (unit.Role==UnitRole.Spy) AdvanceSpy(unit);
        }

        private bool SabotageHasWitness(SimUnit spy)
        {
            int x = GridRoutes.Nearest(spy.X, world.Size);
            int z = GridRoutes.Nearest(spy.Z, world.Size);
            return Witness(Shaman) || braves.Exists(Witness) || enemies.Exists(Witness);

            bool Witness(SimUnit person) =>
                !Allied(person.Tribe,spy.Tribe) && person.IsAlive && !person.IsGhost && !person.IsInsideHut &&
                Math.Abs(GridRoutes.Delta(x, GridRoutes.Nearest(person.X, world.Size), world.Size)) <= 1 &&
                Math.Abs(GridRoutes.Delta(z, GridRoutes.Nearest(person.Z, world.Size), world.Size)) <= 1;
        }

        private void AdvanceSpy(SimUnit spy)
        {
            if (!spy.IsAlive) return;
            if (spy.DisguiseReady>=0 && TickNumber>=spy.DisguiseReady)
            {
                spy.DisguiseTribe=spy.IntendedDisguise;
                spy.DisguiseRole=spy.IntendedRole;
                spy.DisguiseReady=-1;
                spy.MaskTurn=TickNumber;
                // Cancel automatic pursuit. A later explicit attack can reveal the spy.
                if (spy.IsDisguised)
                {
                    foreach (var p in braves) LoseTrail(p);
                    foreach (var p in enemies) LoseTrail(p);
                    LoseTrail(Shaman);
                }
            }

            void LoseTrail(SimUnit person)
            {
                if (person.AttackTarget!=spy || person.InCombat) return;
                CancelAttack(person);
                person.Stop();
            }

            var suspect=spy.InterrogateTarget;
            if (suspect!=null)
            {
                if (!CanAttend(spy) || !suspect.IsAlive || suspect.IsInsideHut || suspect.DisguiseTribe!=spy.Tribe)
                {
                    CancelSabotage(spy);
                    return;
                }
                if (DistanceSquared(spy,suspect)>1)
                {
                    spy.InterrogateArrival=-1;
                    SetMoveGoal(spy,GridRoutes.Nearest(suspect.X,world.Size),GridRoutes.Nearest(suspect.Z,world.Size));
                    return;
                }
                spy.Stop(); Face(spy,suspect.X,suspect.Z);
                if (spy.InterrogateArrival<0) spy.InterrogateArrival=TickNumber;
                if (TickNumber>=spy.InterrogateArrival+1)
                {
                    UnmaskSpy(suspect);
                    CancelSabotage(spy);
                }
                return;
            }
            if (spy.ArsonWood!=null) { AdvanceTimberArson(spy); return; }
            var target=spy.SabotageTarget;
            if (target==null) return;
            if (!CanAttend(spy) || target.Destroyed) { CancelSabotage(spy); return; }
            if (spy.SabotageArrival<0)
            {
                if (CellDistance(spy.X,spy.Z,target.EntranceX,target.EntranceZ)>.2f) return;
                spy.Stop();
                Face(spy,target.X,target.Z);
                spy.SabotageArrival=TickNumber;
            }
            int age=TickNumber-spy.SabotageArrival;
            if (age>=1 && age<=34 && spy.DisplayTribe!=spy.Tribe && !spy.IsInvisible && SabotageHasWitness(spy))
                UnmaskSpy(spy);
            if (age==34)
            {
                // The torch fire starts burning its building eight turns after the sound of the torch.
                sabotageFires.Add((target,TickNumber+8,spy.Tribe));
                SpyLitFire?.Invoke(spy);
                int rx=GridRoutes.Nearest(spy.X+GridRoutes.Delta(target.X,spy.X,world.Size),world.Size);
                int rz=GridRoutes.Nearest(spy.Z+GridRoutes.Delta(target.Z,spy.Z,world.Size),world.Size);
                if (TryMoveCell(ref rx,ref rz)) SetMoveGoal(spy,rx,rz);
            }
            if (age>=66) CancelSabotage(spy);
        }
    }
}
