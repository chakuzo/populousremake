using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    // A network client sends only intent. The host stamps seat and turn, and
    // every peer checks the intent against the world at that turn. No local
    // mouse click is allowed to advance its owner's copy of the world early.
    internal readonly struct ShoreOrder
    {
        internal const int MaxArgs=320;
        internal readonly InfernoOrder Kind;
        internal readonly int[] Values;
        internal ShoreOrder(InfernoOrder kind,params int[] values){Kind=kind;Values=values;}
    }

    public sealed partial class IslandSimulation
    {
        internal sealed partial class PlayerOrders
        {
            internal Func<ShoreOrder,bool> Submit;
            private bool Immediate => Journal==null && Submit==null;

            private bool Send(InfernoOrder kind,params int[] args)
            {
                if(!sim.OnShores || Submit==null || !Translate(sim.Viewer,kind,args,true))return false;
                return Submit(new ShoreOrder(kind,args));
            }

            // A plan and its crew form one command. The crew therefore refers
            // to the actual successful foundation, even after a competing click.
            internal bool RequestPlan(int model,int x,int z,int facing,IReadOnlyList<SimUnit> people)
            {
                if(!sim.OnShores || people.Count>ShoreOrder.MaxArgs-4 ||
                    sim.AssessSettlementPlan(sim.Viewer,model,x,z,facing).BlockedCells!=0)return false;
                var args=new int[people.Count+4];
                args[0]=model;args[1]=x;args[2]=z;args[3]=facing;
                for(int i=0;i<people.Count;i++)args[4+i]=UnitId(people[i]);
                return Send(InfernoOrder.Place,args);
            }

            internal bool Resolve(Tribe seat,ShoreOrder input)
            {
                if(!sim.OnShores || input.Values==null || input.Values.Length>ShoreOrder.MaxArgs)return false;
                using var authority=sim.As(seat);
                var kind=input.Kind;
                var args=(int[])input.Values.Clone();
                if(!Translate(seat,kind,args,false))return false;
                if(kind==InfernoOrder.Place)
                {
                    var site=sim.PlaceSettlementPlan(seat,args[0],args[1],args[2],args[3]);
                    if(site==null)return false;
                    for(int i=4;i<args.Length;i++)
                    {
                        var p=Unit(args[i]);
                        if(site.IsGuardPost ? sim.OrderEnterDwelling(p,site) : sim.OrderBuild(p,site))
                        {
                            p.HoldingGround=false;
                            p.CommandList=null;
                        }
                    }
                    return true;
                }
                if(kind==InfernoOrder.ReleaseWaiters)return sim.ReleaseWaitingGuards()>0;
                return Execute(new JournalOrder(sim.TickNumber,kind,args));
            }

            private static bool StandardSpell(int model)=>model is >=2 and <=17 or 19;
            private bool Castable(int model)=>StandardSpell(model) && (sim.Shores.Map.Totems || !ShoreRules.ShrineOnly(model)) ||
                sim.Shores.Training && ShoreRules.BonusOnly(model);
            private static bool Chargeable(int model)=>StandardSpell(model) && !ShoreRules.ShrineOnly(model);
            private static bool PlanType(int model)=>model is 1 or 4 or 5 or 6 or 7 or 8 or 13 or 14 or 15 or 16 or 17;
            private bool ShrineSite(int id)=>sim.Shores.Map.Totems && id is (int)WorshipSite.Angel or (int)WorshipSite.Volcano;

            private bool Translate(Tribe seat,InfernoOrder kind,int[] a,bool sending)
            {
                int n=a.Length,size=sim.world.Size;
                if(n>ShoreOrder.MaxArgs || sim.SkirmishEnded || !sim.Shores.Playing(seat) || sim.TribeDefeated(seat))return false;
                bool Bit(int i)=>(uint)a[i]<=1;
                bool Cell(int i)=>(uint)a[i]<size && (uint)a[i+1]<size;
                bool Point(int i)=>Math.Abs(Float(a[i]))<=size*2 && Math.Abs(Float(a[i+1]))<=size*2;
                SimUnit Person(int i)
                {
                    int id=a[i];
                    if(id==0)return sim.Shaman;
                    if(id>0)return id<=sim.braves.Count ? sim.braves[id-1] : null;
                    return id<-1 && id>=-1-sim.enemies.Count ? sim.enemies[-2-id] : null;
                }
                bool Own(int i)=>Person(i)?.Tribe==seat;
                bool Enemy(int i)=>Person(i) is {} target && sim.Shores.Hostile(seat,target.Tribe);
                bool Opponent(int i)=>Enemy(i) || Person(0)?.Role==UnitRole.Spy &&
                    Person(i) is { Role: not UnitRole.Shaman } model && model!=Person(0);
                bool Timber(int i)=>(uint)a[i]<sim.woodSources.Count;
                bool Boat(int i,bool mine)=>(uint)a[i]<sim.boats.Count && (!mine || sim.boats[a[i]].Tribe==seat);
                bool Group(int first)
                {
                    var selected=new HashSet<int>();
                    for(int i=first;i<n;i++)if(!Own(i) || !selected.Add(a[i]))return false;
                    return true;
                }
                // Structures leave the live array when demolished. Send their
                // creation serial, never the transient position in that array.
                bool Building(int i,bool enemy=false)
                {
                    int id=a[i];
                    DwellingSite site;
                    if(sending)
                    {
                        if(enemy && id>=0 && id<FoundationOrderOffset)
                        {
                            if(id>=sim.dakiniBuildings.Count)return false;
                            site=sim.dakiniBuildings[id].Settlement;
                        }
                        else
                        {
                            if(enemy && id<FoundationOrderOffset)return false;
                            int at=enemy ? id-FoundationOrderOffset : id;
                            if((uint)at>=sim.dwellings.Count)return false;
                            site=sim.dwellings[at];
                        }
                        if(site==null)return false;
                        a[i]=site.Serial;
                    }
                    else
                    {
                        int at=sim.dwellings.FindIndex(s=>s.Serial==id);
                        if(at<0)return false;
                        site=sim.dwellings[at];
                        a[i]=enemy ? sim.WallOrderId(site.AssaultTarget) : at;
                        if(a[i]<0)return false;
                    }
                    return enemy ? sim.Shores.Hostile(seat,site.Tribe) && site.AssaultTarget?.Destroyed==false : site.Tribe==seat;
                }
                bool Commands()
                {
                    if(n<4 || n>1+3*FollowerCommandList.Capacity || n%3!=1 || !Own(0) ||
                        kind==InfernoOrder.FollowUp && n!=4)return false;
                    for(int i=1;i<n;i+=3)
                    {
                        int j=i+1;
                        bool valid=(FollowerAction)a[i] switch
                        {
                            FollowerAction.Walk or FollowerAction.Patrol or FollowerAction.Advance=>Cell(j),
                            FollowerAction.Settlement or FollowerAction.Build or FollowerAction.Dismantle=>Building(j),
                            FollowerAction.Opponent=>Opponent(j),
                            FollowerAction.Building=>Building(j,true),
                            FollowerAction.Timber=>Timber(j),
                            FollowerAction.Worship=>ShrineSite(a[j]),
                            FollowerAction.Board=>Boat(j,false),
                            FollowerAction.Escort=>a[j]==0 && a[j+1]==0,
                            _=>false
                        };
                        if(!valid)return false;
                    }
                    return true;
                }

                return kind switch
                {
                    InfernoOrder.Move or InfernoOrder.GatheringMove=>n==3 && Own(0) && Cell(1),
                    InfernoOrder.GatheringGroup=>n>=3 && Cell(0) && Group(2),
                    InfernoOrder.GatheringIdle=>n==2 && Cell(0),
                    InfernoOrder.Preach=>n==3 && Own(0) && Point(1),
                    InfernoOrder.Stop or InfernoOrder.HoldGround or InfernoOrder.ExitTower=>n==1 && Own(0),
                    InfernoOrder.SkyBolt=>n==2 && Bit(1) && sim.DragonById(a[0]) is { } flying && sim.Shores.Hostile(seat,flying.Tribe),
                    InfernoOrder.FocusDragon=>n==2 && Own(0) && Person(0).Role==UnitRole.Firewarrior &&
                        sim.DragonById(a[1]) is { } dragon && sim.Shores.Hostile(seat,dragon.Tribe),
                    InfernoOrder.Attack=>n==2 && Own(0) && Opponent(1),
                    InfernoOrder.Interrogate=>n==2 && Own(0) && Enemy(1),
                    InfernoOrder.ExposeSpy=>n==1 && Enemy(0) && Person(0).DisplayTribe==seat,
                    InfernoOrder.AttackBuilding or InfernoOrder.Sabotage=>n==2 && Own(0) && Building(1,true),
                    InfernoOrder.Worship=>n==2 && Own(0) && ShrineSite(a[1]),
                    InfernoOrder.Charge=>n==2 && Chargeable(a[0]) && Bit(1),
                    InfernoOrder.FocusCharge=>n==1 && Chargeable(a[0]),
                    InfernoOrder.AllCharge=>n==2 && Bit(0) && Bit(1),
                    InfernoOrder.Place=>n>=4 && PlanType(a[0]) && Cell(1) && (uint)a[3]<4 && Group(4),
                    InfernoOrder.Cancel=>n==1 && Building(0),
                    InfernoOrder.Build or InfernoOrder.Enter or InfernoOrder.Train or InfernoOrder.Dismantle=>
                        n==2 && Own(0) && Building(1),
                    InfernoOrder.BurnTimber or InfernoOrder.Gather=>n==2 && Own(0) && Timber(1),
                    InfernoOrder.Escort=>n==2 && Own(0) && Own(1) && Person(1).Role==UnitRole.Shaman,
                    InfernoOrder.ReleaseEscort=>n==1 && Own(0) && Person(0).Role==UnitRole.Shaman,
                    InfernoOrder.Board=>n==2 && Own(0) && Boat(1,false),
                    InfernoOrder.Sail or InfernoOrder.Land=>n==3 && Boat(0,true) && Cell(1),
                    InfernoOrder.ReleaseCrew=>n==2 && Boat(0,true) && Bit(1),
                    InfernoOrder.LeaveVehicle=>n==2 && Boat(0,true) && Own(1) && Person(1).Boat==sim.boats[a[0]],
                    InfernoOrder.Disguise=>n==2 && Own(0) && sim.Shores.Playing((Tribe)a[1]),
                    InfernoOrder.SetDismantle=>n==2 && Building(0) && Bit(1),
                    InfernoOrder.ReleaseResident=>n==2 && Building(0) && (a[1]==-1 || Own(1)),
                    InfernoOrder.SendNearest=>n==2 && Own(0) && PlanType(a[1]),
                    InfernoOrder.Cast=>n==3 && Castable(a[0]) && Point(1),
                    InfernoOrder.ApproachSpell=>n==4 && Castable(a[0]) && Point(1) && Bit(3),
                    InfernoOrder.RemoveSwamp=>n==2 && (uint)a[0]<size*2 && (uint)a[1]<size*2,
                    InfernoOrder.Rally=>n==3 && Building(0) && (Cell(1) || a[1]==-1 && a[2]==-1),
                    InfernoOrder.RallyShaman=>n==1 && Building(0),
                    InfernoOrder.GatheringCommands or InfernoOrder.AppendGatheringCommands or InfernoOrder.FollowUp=>Commands(),
                    InfernoOrder.ReleaseWaiters=>n==0,
                    _=>false
                };
            }
        }
    }
}
