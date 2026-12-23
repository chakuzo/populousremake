using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PopulousRemake
{
    internal enum InfernoOrder : byte
    {
        Move = 1, Preach = 2, Stop = 3, Attack = 4, AttackBuilding = 5, Worship = 6, Charge = 7, Place = 8, Cancel = 9, Build = 10, Enter = 11, Train = 12, ExitTower = 13, Gather = 14, Escort = 15, ReleaseEscort = 16, Board = 17, Sail = 18, Land = 19, Disguise = 20, Sabotage = 21, Interrogate = 22, Dismantle = 23, SetDismantle = 24, ReleaseResident = 25, SendNearest = 26, HutBuild = 27, HutTrain = 28, HutRecruit = 29, Cast = 30,
        Group = 31, IdleGroup = 32, Rally = 33, ExposeSpy = 34, BurnTimber = 35, ReleaseCrew = 36,
        FocusCharge = 37, AllCharge = 38, CommandList = 39, ReleaseWaiters = 40, AppendCommands = 41,
        GatheringMove = 42, GatheringGroup = 43, GatheringIdle = 44, GatheringCommands = 45, AppendGatheringCommands = 46,
        ApproachSpell = 47, RemoveSwamp = 48, FocusDragon = 49, FollowUp = 50, HoldGround = 51, SkyBolt = 52,
        RallyShaman = 53, LeaveVehicle = 54
    }

    internal sealed class JournalOrder
    {
        internal readonly int Turn;
        internal readonly InfernoOrder Kind;
        internal readonly int[] Arguments;

        internal JournalOrder(int turn, InfernoOrder kind, params int[] arguments)
        {
            Turn=turn; Kind=kind; Arguments=arguments;
        }
    }

    public sealed partial class IslandSimulation
    {
        private PlayerOrders playerOrders;
        internal PlayerOrders Orders => playerOrders ??= new PlayerOrders(this);

        // Rules called by the stewards and by accepted commands. The
        // local intent queue belongs exclusively to the human player.
        private bool CastModel(int model,float x,float z) => model switch
        {
            2=>CastBlast(x,z), 3=>CastLightning(x,z), 4 or 11=>CastHazard(model,x,z),
            5=>CastSwarm(x,z), 6 or 19=>CastEnchantment(model,x,z), 7=>CastHypnotism(x,z),
            8 or 16=>CastFireDisaster(model,x,z), 9 or 13=>CastSummon(model,x,z),
            10 or 14=>CastGroundSpell(model,x,z), 12=>CastLandBridge(x,z),
            15=>CastFlatten(x,z), 17=>CastConvert(x,z), 18 or 20 or 21=>CastExceptional(model,x,z),
            _=>false
        };

        // The UI and replay both use these normal unit, settlement and spell entry points.
        // Rival decisions run inside Tick and are reconstructed from the original seed.
        internal sealed partial class PlayerOrders
        {
            private readonly IslandSimulation sim;
            internal InfernoJournal Journal { get; set; }

            internal PlayerOrders(IslandSimulation sim) => this.sim=sim;
            private static int Bits(float input) => BitConverter.SingleToInt32Bits(input);
            private static float Float(int bits) => BitConverter.Int32BitsToSingle(bits);
            internal int UnitId(SimUnit u)
            {
                if(u==null)return -1;
                if(u==sim.Shaman)return 0;
                if(u.Tribe!=Tribe.Blue)return -2-sim.enemies.IndexOf(u);
                int slot=sim.braves.IndexOf(u);
                return slot<0 ? -1 : slot+1;
            }
            private SimUnit Unit(int id) => id==-1 ? null : id==0 ? sim.Shaman : id>0 ? sim.braves[id-1] : sim.enemies[-2-id];

            private int HutId(TrainingHut h) => sim.dwellings.FindIndex(d=>d.Construction==h);
            private TrainingHut Hut(int id) => sim.dwellings[id].Construction;

            private T Apply<T>(InfernoOrder kind,int[] args,Func<T> action)
            {
                if (Submit!=null)
                {
                    if (typeof(T)==typeof(bool))return (T)(object)Send(kind,args);
                    if (typeof(T)==typeof(int))return (T)(object)(Send(kind,args) ? 1 : 0);
                    return default;
                }
                var result=action();
                if (result is not null && !(result is bool accepted && !accepted) && !(result is int n && n==0))
                {
                    ReplacePreviousList(kind,args);
                    Journal?.Add(new JournalOrder(sim.TickNumber,kind,args));
                }
                return result;
            }

            internal bool OrderMove(SimUnit person, int x, int z)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderMove(person, x, z);
                return Apply(InfernoOrder.Move, new[]{UnitId(person), x, z},
                    ()=>sim.OrderMove(person, x, z));
            }

            internal bool OrderGroundMove(SimUnit person,int x,int z)
            {
                if (!sim.IsFourTribeMatch || person==sim.Leader || person?.Boat!=null) return OrderMove(person,x,z);
                if (Immediate) return sim.OrderGatheringMove(person,x,z);
                return Apply(InfernoOrder.GatheringMove,new[]{UnitId(person),x,z},()=>sim.OrderGatheringMove(person,x,z));
            }

            internal bool OrderPreach(SimUnit person, float fx, float fz)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderPreach(person, fx, fz);
                return Apply(InfernoOrder.Preach, new[]{UnitId(person), Bits(fx), Bits(fz)},
                    ()=>sim.OrderPreach(person, fx, fz));
            }

            internal bool HoldGround(SimUnit person) =>
                Apply(InfernoOrder.HoldGround,new[]{UnitId(person)},()=>sim.OrderHoldGround(person));

            internal bool OrderStop(SimUnit person)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderStop(person);
                return Apply(InfernoOrder.Stop, new[]{UnitId(person)},
                    ()=>sim.OrderStop(person));
            }

            internal bool OrderAttack(SimUnit person, SimUnit target)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderAttack(person, target);
                return Apply(InfernoOrder.Attack, new[]{UnitId(person), UnitId(target)},
                    ()=>sim.OrderAttack(person, target));
            }

            internal bool OrderBuildingAttack(SimUnit person, DakiniBuilding wall)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.BeginBuildingAttack(person,wall,areaOrder:true);
                return Apply(InfernoOrder.AttackBuilding, new[]{UnitId(person), sim.WallOrderId(wall)},
                    ()=>sim.BeginBuildingAttack(person,wall,areaOrder:true));
            }

            internal bool OrderWorship(SimUnit person, WorshipSite worship)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderWorship(person, worship);
                return Apply(InfernoOrder.Worship, new[]{UnitId(person), (int)worship},
                    ()=>sim.OrderWorship(person, worship));
            }

            internal bool SetSpellCharging(int model, bool enabled)
            {
                if (Immediate) return sim.SetSpellCharging(model, enabled);
                return Apply(InfernoOrder.Charge, new[]{model, enabled ? 1 : 0},
                    ()=>sim.SetSpellCharging(model, enabled));
            }

            internal bool FocusSpellCharging(int model) =>
                Apply(InfernoOrder.FocusCharge, new[]{model}, ()=>sim.FocusSpellCharging(model));

            internal bool SetAllSpellCharging(bool enabled, bool includeGhost) =>
                Apply(InfernoOrder.AllCharge, new[]{enabled ? 1 : 0, includeGhost ? 1 : 0},
                    ()=>sim.SetAllSpellCharging(enabled, includeGhost));

            internal DwellingSite PlaceSettlementPlan(Tribe tribe, int model, int x, int z, int orientation = 0)
            {
                if (Immediate) return sim.PlaceSettlementPlan(tribe, model, x, z, orientation);
                return Apply(InfernoOrder.Place, new[]{(int)tribe, model, x, z, orientation},
                    ()=>sim.PlaceSettlementPlan(tribe, model, x, z, orientation));
            }

            internal bool CancelSettlementPlan(DwellingSite site)
            {
                if (Immediate) return sim.CancelSettlementPlan(site);
                return Apply(InfernoOrder.Cancel, new[]{sim.dwellings.IndexOf(site)},
                    ()=>sim.CancelSettlementPlan(site));
            }

            internal bool OrderBuild(SimUnit person, DwellingSite site)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderBuild(person, site);
                return Apply(InfernoOrder.Build, new[]{UnitId(person), sim.dwellings.IndexOf(site)},
                    ()=>sim.OrderBuild(person, site));
            }

            internal bool OrderEnterDwelling(SimUnit person, DwellingSite site)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return EnterDwelling(person, site);
                return Apply(InfernoOrder.Enter, new[]{UnitId(person), sim.dwellings.IndexOf(site)},
                    ()=>EnterDwelling(person, site));
            }

            // A fresh doorway order interrupts fleeing. An automatic invitation
            // from a house must still wait for the resident to recover.
            private bool EnterDwelling(SimUnit person,DwellingSite site)
            {
                if (!sim.OrderEnterDwelling(person,site)) return false;
                if (sim.ResumeAfterPanic) person.PanicUntil=0;
                return true;
            }

            internal bool OrderTrain(SimUnit person, DwellingSite site)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderTrain(person, site);
                return Apply(InfernoOrder.Train, new[]{UnitId(person), sim.dwellings.IndexOf(site)},
                    ()=>sim.OrderTrain(person, site));
            }

            internal bool OrderExitTower(SimUnit person)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderExitTower(person);
                return Apply(InfernoOrder.ExitTower, new[]{UnitId(person)},
                    ()=>sim.OrderExitTower(person));
            }

            internal bool OrderBurnTimber(SimUnit person,WoodSource wood) =>
                Apply(InfernoOrder.BurnTimber,new[]{UnitId(person),sim.woodSources.IndexOf(wood)},()=>sim.OrderBurnTimber(person,wood));

            internal bool OrderGatherWood(SimUnit person, WoodSource wood)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderGatherWood(person, wood);
                return Apply(InfernoOrder.Gather, new[]{UnitId(person), sim.woodSources.IndexOf(wood)},
                    ()=>sim.OrderGatherWood(person, wood));
            }

            internal bool OrderGuardShaman(SimUnit person, SimUnit target)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderGuardShaman(person, target);
                return Apply(InfernoOrder.Escort, new[]{UnitId(person), UnitId(target)},
                    ()=>sim.OrderGuardShaman(person, target));
            }

            internal int ReleaseShamanGuards(SimUnit person)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.ReleaseShamanGuards(person);
                return Apply(InfernoOrder.ReleaseEscort, new[]{UnitId(person)},
                    ()=>sim.ReleaseShamanGuards(person));
            }

            internal bool OrderBoard(SimUnit person, SimBoat boat)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderBoard(person, boat);
                return Apply(InfernoOrder.Board, new[]{UnitId(person), sim.boats.IndexOf(boat)},
                    ()=>sim.OrderBoard(person, boat));
            }

            internal bool OrderBoatMove(SimBoat boat, int x, int z)
            {
                if (Immediate) return sim.OrderBoatMove(boat, x, z);
                return Apply(InfernoOrder.Sail, new[]{sim.boats.IndexOf(boat), x, z},
                    ()=>sim.OrderBoatMove(boat, x, z));
            }

            internal bool OrderReleaseCrew(SimBoat boat, bool all)
            {
                if (Immediate) return sim.OrderReleaseCrew(boat,all);
                return Apply(InfernoOrder.ReleaseCrew,new[]{sim.boats.IndexOf(boat),all ? 1 : 0},
                    ()=>sim.OrderReleaseCrew(boat,all));
            }

            internal bool OrderLeaveVehicle(SimBoat vessel,SimUnit rider)
            {
                if(Immediate)return sim.OrderLeaveVehicle(vessel,rider);
                return Apply(InfernoOrder.LeaveVehicle,new[]{sim.boats.IndexOf(vessel),UnitId(rider)},
                    ()=>sim.OrderLeaveVehicle(vessel,rider));
            }

            internal bool OrderDisembark(SimBoat boat, int x, int z)
            {
                if (Immediate) return sim.OrderDisembark(boat, x, z);
                return Apply(InfernoOrder.Land, new[]{sim.boats.IndexOf(boat), x, z},
                    ()=>sim.OrderDisembark(boat, x, z));
            }

            internal bool OrderDisguise(SimUnit person, Tribe tribe)
            {
                if (Immediate) return sim.OrderDisguise(person, tribe);
                return Apply(InfernoOrder.Disguise, new[]{UnitId(person), (int)tribe},
                    ()=>sim.OrderDisguise(person, tribe));
            }

            internal bool ExposeEnemySpy(SimUnit suspect)
            {
                if (Immediate) return sim.ExposeEnemySpy(suspect);
                return Apply(InfernoOrder.ExposeSpy, new[]{UnitId(suspect)}, ()=>sim.ExposeEnemySpy(suspect));
            }

            internal bool OrderSabotage(SimUnit person, DakiniBuilding wall)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderSabotage(person, wall);
                return Apply(InfernoOrder.Sabotage, new[]{UnitId(person), sim.WallOrderId(wall)},
                    ()=>sim.OrderSabotage(person, wall));
            }

            internal bool OrderInterrogate(SimUnit person, SimUnit target)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderInterrogate(person, target);
                return Apply(InfernoOrder.Interrogate, new[]{UnitId(person), UnitId(target)},
                    ()=>sim.OrderInterrogate(person, target));
            }

            internal bool OrderDismantle(SimUnit person, DwellingSite site)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderDismantle(person, site);
                return Apply(InfernoOrder.Dismantle, new[]{UnitId(person), sim.dwellings.IndexOf(site)},
                    ()=>sim.OrderDismantle(person, site));
            }

            internal bool SetSettlementDismantle(DwellingSite site, bool enabled)
            {
                if (Immediate) return sim.SetSettlementDismantle(site, enabled);
                return Apply(InfernoOrder.SetDismantle, new[]{sim.dwellings.IndexOf(site), enabled ? 1 : 0},
                    ()=>sim.SetSettlementDismantle(site, enabled));
            }

            internal bool ReleaseSettlementOccupant(DwellingSite site, SimUnit optional = null)
            {
                if (Immediate) return sim.ReleaseSettlementOccupant(site, optional);
                return Apply(InfernoOrder.ReleaseResident, new[]{sim.dwellings.IndexOf(site), UnitId(optional)},
                    ()=>sim.ReleaseSettlementOccupant(site, optional));
            }

            internal DwellingSite SendToNearestSettlement(SimUnit person, int model)
            {
                if (Submit!=null)
                {
                    var site=sim.dwellings.Where(d=>d.Tribe==sim.Viewer && d.PlanModel==model && d.Complete && !d.Dismantling)
                        .OrderBy(d=>sim.CellDistance(person.X,person.Z,d.X,d.Z)).FirstOrDefault();
                    return site!=null && Send(InfernoOrder.SendNearest,UnitId(person),model) ? site : null;
                }
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.SendToNearestSettlement(person, model);
                return Apply(InfernoOrder.SendNearest, new[]{UnitId(person), model},
                    ()=>sim.SendToNearestSettlement(person, model));
            }

            internal bool OrderBuild(SimUnit person, TrainingHut hut)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderBuild(person, hut);
                return Apply(InfernoOrder.HutBuild, new[]{UnitId(person), HutId(hut)},
                    ()=>sim.OrderBuild(person, hut));
            }

            internal bool OrderTrain(SimUnit person, TrainingHut hut)
            {
                if (Immediate && person?.CommandList==null && person?.HoldingGround!=true) return sim.OrderTrain(person, hut);
                return Apply(InfernoOrder.HutTrain, new[]{UnitId(person), HutId(hut)},
                    ()=>sim.OrderTrain(person, hut));
            }

            internal SimUnit OrderIdleBraveToTrain(TrainingHut hut)
            {
                if (Immediate) return sim.OrderIdleBraveToTrain(hut);
                return Apply(InfernoOrder.HutRecruit, new[]{HutId(hut)},
                    ()=>sim.OrderIdleBraveToTrain(hut));
            }

            internal bool OrderFocusDragon(SimUnit person,SummonedAngel dragon)
            {
                if (person==null || dragon==null) return false;
                return Apply(InfernoOrder.FocusDragon,new[]{UnitId(person),dragon.Id},
                    ()=>sim.FocusDragon(person,dragon.Id));
            }

            internal bool OrderSkyBolt(SummonedAngel dragon,bool autoCast)
            {
                if(dragon==null)return false;
                return Apply(InfernoOrder.SkyBolt,new[]{dragon.Id,autoCast?1:0},
                    ()=>sim.SkyBolt(dragon.Id,autoCast));
            }

            internal bool CastSpell(int model, float fx, float fz)
            {
                if (Immediate) return sim.CastModel(model, fx, fz);
                return Apply(InfernoOrder.Cast, new[]{model, Bits(fx), Bits(fz)},
                    ()=>sim.CastModel(model, fx, fz));
            }

            internal bool ApproachSpell(int model,float x,float z,bool autoCast) =>
                Apply(InfernoOrder.ApproachSpell,new[]{model,Bits(x),Bits(z),autoCast?1:0},
                    ()=>sim.ApproachPlayerSpell(model,x,z,autoCast));

            internal bool RemoveSwamp(float x,float z)
            {
                // A map cell is two native pointer units across. Its centre is the odd half.
                int Half(float v)=>(int)Math.Floor(GridRoutes.Wrap(v+.5f,sim.world.Size)*2);
                int hx=Half(x),hz=Half(z);
                if (Immediate) return sim.OrderRemoveSwamp(hx,hz);
                return Apply(InfernoOrder.RemoveSwamp,new[]{hx,hz},()=>sim.OrderRemoveSwamp(hx,hz));
            }

            internal bool TryOrderGroupMove(IReadOnlyList<SimUnit> group,int x,int z,out int ordered)
            {
                bool gather=sim.IsFourTribeMatch;
                if (Immediate) return sim.TryOrderGroupMove(group,x,z,out ordered,gather);
                var args=new int[group.Count+2];
                args[0]=x; args[1]=z;
                for(int i=0;i<group.Count;i++) args[i+2]=UnitId(group[i]);
                if (Submit!=null)
                {
                    ordered=Send(InfernoOrder.GatheringGroup,args) ? group.Count : 0;
                    return ordered>0;
                }
                bool accepted=sim.TryOrderGroupMove(group,x,z,out ordered,gather);
                if(accepted && ordered>0) Journal.Add(new JournalOrder(sim.TickNumber,gather ? InfernoOrder.GatheringGroup : InfernoOrder.Group,args));
                return accepted;
            }

            internal bool TryOrderIdleBraves(int x,int z,out int ordered)
            {
                bool gather=sim.IsFourTribeMatch;
                if (Submit!=null)
                {
                    ordered=Send(InfernoOrder.GatheringIdle,x,z) ? sim.MyPeople.Count(sim.IsIdleBrave) : 0;
                    return ordered>0;
                }
                bool accepted=sim.TryOrderIdleBraves(x,z,out ordered,gather);
                if(Journal!=null && accepted && ordered>0) Journal.Add(new JournalOrder(sim.TickNumber,gather ? InfernoOrder.GatheringIdle : InfernoOrder.IdleGroup,x,z));
                return accepted;
            }

            internal bool SetRallyPoint(TrainingHut hut,(int x,int z)? cell)
            {
                if(Immediate) return sim.SetRallyPoint(hut,cell);
                return Apply(InfernoOrder.Rally,new[]{HutId(hut),cell?.x??-1,cell?.z??-1},()=>sim.SetRallyPoint(hut,cell));
            }

            // Only the building travels over the wire. The simulation resolves
            // its owner's leader on dispatch, independent of the local viewer.
            internal bool SetShamanRally(TrainingHut hut)
            {
                if(!sim.OnShores)return false;
                if(Immediate)return sim.SetFlag(hut,null,true);
                return Apply(InfernoOrder.RallyShaman,new[]{HutId(hut)},()=>sim.SetFlag(hut,null,true));
            }

            internal void Replay(JournalOrder order)
            {
                if(!Execute(order))throw new InvalidDataException($"Cannot replay {order.Kind} on turn {order.Turn}.");
            }

            private bool Execute(JournalOrder order)
            {
                var a=order.Arguments;
                bool accepted=order.Kind switch
                {
                    InfernoOrder.RemoveSwamp=>sim.OrderRemoveSwamp(a[0],a[1]),
                    InfernoOrder.Move=>sim.OrderMove(Unit(a[0]), a[1], a[2]),
                    InfernoOrder.Preach=>sim.OrderPreach(Unit(a[0]), Float(a[1]), Float(a[2])),
                    InfernoOrder.HoldGround=>sim.OrderHoldGround(Unit(a[0])),
                    InfernoOrder.Stop=>sim.OrderStop(Unit(a[0])),
                    InfernoOrder.Attack=>sim.OrderAttack(Unit(a[0]), Unit(a[1])),
                    InfernoOrder.AttackBuilding=>sim.BeginBuildingAttack(Unit(a[0]),sim.WallFromOrder(a[1]),areaOrder:true),
                    InfernoOrder.Worship=>sim.OrderWorship(Unit(a[0]), (WorshipSite)a[1]),
                    InfernoOrder.Charge=>sim.SetSpellCharging(a[0], a[1]!=0),
                    InfernoOrder.GatheringMove=>sim.OrderGatheringMove(Unit(a[0]),a[1],a[2]),
                    InfernoOrder.GatheringGroup=>sim.TryOrderGroupMove(a.Skip(2).Select(Unit).ToArray(),a[0],a[1],out _,true),
                    InfernoOrder.GatheringIdle=>sim.TryOrderIdleBraves(a[0],a[1],out _,true),
                    InfernoOrder.GatheringCommands=>ReplayCommandList(a,false,true),
                    InfernoOrder.AppendGatheringCommands=>ReplayCommandList(a,true,true),
                    InfernoOrder.FollowUp=>ReplayCommandList(a,true,true,followUp:true),
                    InfernoOrder.CommandList=>ReplayCommandList(a,false),
                    InfernoOrder.AppendCommands=>ReplayCommandList(a,true),
                    InfernoOrder.ReleaseWaiters=>a[0]>0 && sim.ReleaseWaitingGuards()==a[0],
                    InfernoOrder.FocusCharge=>sim.FocusSpellCharging(a[0]),
                    InfernoOrder.AllCharge=>(a[0] is 0 or 1) && (a[1] is 0 or 1) && sim.SetAllSpellCharging(a[0]!=0,a[1]!=0),
                    InfernoOrder.Place=>sim.PlaceSettlementPlan((Tribe)a[0], a[1], a[2], a[3], a[4])!=null,
                    InfernoOrder.Cancel=>sim.CancelSettlementPlan(sim.dwellings[a[0]]),
                    InfernoOrder.Build=>sim.OrderBuild(Unit(a[0]), sim.dwellings[a[1]]),
                    InfernoOrder.Enter=>EnterDwelling(Unit(a[0]), sim.dwellings[a[1]]),
                    InfernoOrder.Train=>sim.OrderTrain(Unit(a[0]), sim.dwellings[a[1]]),
                    InfernoOrder.ExitTower=>sim.OrderExitTower(Unit(a[0])),
                    InfernoOrder.BurnTimber=>sim.OrderBurnTimber(Unit(a[0]),sim.woodSources[a[1]]),
                    InfernoOrder.Gather=>sim.OrderGatherWood(Unit(a[0]), sim.woodSources[a[1]]),
                    InfernoOrder.Escort=>sim.OrderGuardShaman(Unit(a[0]), Unit(a[1])),
                    InfernoOrder.ReleaseEscort=>sim.ReleaseShamanGuards(Unit(a[0]))>0,
                    InfernoOrder.Board=>sim.OrderBoard(Unit(a[0]), sim.boats[a[1]]),
                    InfernoOrder.Sail=>sim.OrderBoatMove(sim.boats[a[0]], a[1], a[2]),
                    InfernoOrder.ReleaseCrew=>a[0]>=0 && a[0]<sim.boats.Count && (a[1]==0 || a[1]==1) && sim.OrderReleaseCrew(sim.boats[a[0]],a[1]==1),
                    InfernoOrder.LeaveVehicle=>(uint)a[0]<sim.boats.Count && sim.OrderLeaveVehicle(sim.boats[a[0]],Unit(a[1])),
                    InfernoOrder.Land=>sim.OrderDisembark(sim.boats[a[0]], a[1], a[2]),
                    InfernoOrder.Disguise=>sim.OrderDisguise(Unit(a[0]), (Tribe)a[1]),
                    InfernoOrder.ExposeSpy=>sim.ExposeEnemySpy(Unit(a[0])),
                    InfernoOrder.Sabotage=>sim.OrderSabotage(Unit(a[0]), sim.WallFromOrder(a[1])),
                    InfernoOrder.Interrogate=>sim.OrderInterrogate(Unit(a[0]), Unit(a[1])),
                    InfernoOrder.Dismantle=>sim.OrderDismantle(Unit(a[0]), sim.dwellings[a[1]]),
                    InfernoOrder.SetDismantle=>sim.SetSettlementDismantle(sim.dwellings[a[0]], a[1]!=0),
                    InfernoOrder.ReleaseResident=>sim.ReleaseSettlementOccupant(sim.dwellings[a[0]], Unit(a[1])),
                    InfernoOrder.SendNearest=>sim.SendToNearestSettlement(Unit(a[0]), a[1])!=null,
                    InfernoOrder.HutBuild=>sim.OrderBuild(Unit(a[0]), Hut(a[1])),
                    InfernoOrder.HutTrain=>sim.OrderTrain(Unit(a[0]), Hut(a[1])),
                    InfernoOrder.HutRecruit=>sim.OrderIdleBraveToTrain(Hut(a[0]))!=null,
                    InfernoOrder.FocusDragon=>sim.FocusDragon(Unit(a[0]),a[1]),
                    InfernoOrder.SkyBolt=>a[1] is 0 or 1 && sim.SkyBolt(a[0],a[1]!=0),
                    InfernoOrder.Cast=>sim.CastModel(a[0], Float(a[1]), Float(a[2])),
                    InfernoOrder.ApproachSpell=>(a[3] is 0 or 1) && sim.ApproachPlayerSpell(a[0],Float(a[1]),Float(a[2]),a[3]!=0),
                    InfernoOrder.Group=>sim.TryOrderGroupMove(a.Skip(2).Select(Unit).ToArray(),a[0],a[1],out _),
                    InfernoOrder.IdleGroup=>sim.TryOrderIdleBraves(a[0],a[1],out _),
                    InfernoOrder.Rally=>sim.SetRallyPoint(Hut(a[0]),a[1]<0 ? null : (a[1],a[2])),
                    InfernoOrder.RallyShaman=>sim.SetFlag(Hut(a[0]),null,true),
                    _=>false
                };
                if(accepted)ReplacePreviousList(order.Kind,a);
                return accepted;
            }
        }
    }
}
