using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal event System.Action<Tribe,bool> SpyInspected;

        private sealed partial class ShoreSteward
        {
            private int nextRound,routeStep,watchUntil,nextWatch;
            private DwellingSite watch;

            private bool TimeInCamp(int needed)
            {
                if(turn+needed<nextRaid)return true;
                // A launch may still be waiting for timber when the raid
                // clock expires. Stay active until a real boat is ready.
                if(!Naval || transport!=null || !Rival(opponent) || RoadTo(RaidGoal(opponent)))return false;
                foreach(var boat in sim.boats)
                    if(AvailableAtPort(boat))return false;
                return true;
            }

            private bool AtLeisure(int needed) => !bridging && !sim.IsShamanCasting && Free(leader) &&
                leader.Residence==null && sim.CellDistance(leader.X,leader.Z,home.x,home.z)<121 && TimeInCamp(needed);

            private bool BeginWatch(DwellingSite tower)
            {
                if(turn<nextWatch || watch!=null || !AtLeisure(156) || TownThreat()!=null ||
                   sim.CellDistance(tower.X,tower.Z,home.x,home.z)>196 ||
                   !sim.CanReachCell(leader,tower.Construction.ApproachX,tower.Construction.ApproachZ) ||
                   !sim.OrderEnterDwelling(leader,tower))return false;
                watch=tower;
                watchUntil=0;
                nextWatch=turn+510;
                return true;
            }

            // Keep the higher casting position during an attack. A column
            // setting out, a bridge or a boat always preempts the watch.
            private void EndWatch(bool alarm)
            {
                if(watch==null)return;
                if(!leader.IsAlive || leader.Residence!=watch)
                {
                    watch=null;
                    return;
                }
                if(sim.IsShamanCasting)return;
                if(watchUntil==0 && leader.InGuardTower)watchUntil=turn+96+campSlot*7;
                if(!bridging && (alarm || TimeInCamp(24) && (watchUntil==0 ? turn<nextWatch-210 : turn<watchUntil)))return;
                if(sim.OrderExitTower(leader))
                {
                    watch=null;
                    nextRound=turn+24;
                }
            }

            private static readonly (int x,int z)[] rounds={
                (2,3),(-3,1),(1,-3),(4,0),(-1,4),(-4,-2),(3,-2),(0,0)
            };

            private void VisitCamp()
            {
                if(turn<nextRound || !AtLeisure(48))return;
                nextRound=turn+72;
                if(ScoutForRecruits())return;
                for(int i=0;i<rounds.Length;i++)
                {
                    var offset=rounds[(sim.Shores.Seed+campSlot*3+routeStep++)%rounds.Length];
                    var p=design.Camp(campSlot,offset.x,offset.z);
                    if(sim.CellDistance(leader.X,leader.Z,p.x,p.z)<4 ||
                       !sim.CanReachCell(leader,p.x,p.z) || !sim.OrderMove(leader,p.x,p.z))continue;
                    nextRound=turn+144+(campSlot*23+routeStep*37)%108;
                    break;
                }
            }

            // Remember a missed check until the visitor has actually left.
            // Changing masks or standing still in front of another guard
            // must not grant the camp a fresh roll every decision.
            private sealed class Visit
            {
                internal SimUnit Visitor;
                internal int LastSeen;
                internal bool Checked, Challenge;
            }

            private readonly List<Visit> visits=new();
            private int inspections;

            private bool ChallengeVisitor()
            {
                int chance=Level switch
                {
                    ShorePlayer.Easy=>10,
                    ShorePlayer.Medium=>35,
                    ShorePlayer.Hard=>70,
                    _=>100
                };
                // Local deterministic stream. A failed inspection never
                // advances the game's combat, terrain or unit rolls.
                unchecked
                {
                    uint h=(uint)sim.Shores.Seed + 0x9e3779b9u*(uint)(1+(int)seat) + 0x85ebca6bu*(uint)++inspections;
                    h=(h^(h>>16))*0x7feb352du;
                    h=(h^(h>>15))*0x846ca68bu;
                    h^=h>>16;
                    return h%100<chance;
                }
            }

            private bool InVillage(SimUnit person)
            {
                if(sim.CellDistance(home.x,home.z,person.X,person.Z)<=144)return true;
                foreach(var site in sim.dwellings)
                    if(site.Tribe==seat && site.Complete && !site.Dismantling &&
                       sim.CellDistance(site.X,site.Z,person.X,person.Z)<=36)return true;
                return false;
            }

            private bool NearPatrol(SimUnit visitor)
            {
                bool Nearby(SimUnit p)=>p.IsAlive && !p.IsGhost && !p.IsInsideHut && p.Boat==null &&
                    sim.CellDistance(p.X,p.Z,visitor.X,visitor.Z)<=16;
                if(Nearby(leader))return true;
                foreach(var p in ours)if(Nearby(p))return true;
                return false;
            }

            private SimUnit Inspector(SimUnit visitor,int reachSquared)
            {
                SimUnit closest=null;
                float best=float.MaxValue;
                int x=GridRoutes.Nearest(visitor.X,design.Size),z=GridRoutes.Nearest(visitor.Z,design.Size);
                void Consider(SimUnit p)
                {
                    float d=sim.CellDistance(p.X,p.Z,visitor.X,visitor.Z);
                    if(d>reachSquared || p.Role==UnitRole.Spy || !Usable(p) ||
                        p.Role==UnitRole.Preacher && (p.IsInsideHut || p.HasPreachOrder || p.SermonStart>=0) ||
                       p.IsGhost || p.BoardingBoat!=null || p.HasAttackOrder || p.HutOrder!=null && !p.Sheltered && !p.HutOrder.Workers.Contains(p) ||
                       sim.HasWorshipOrder(p) ||
                       sim.Casting(p) || !sim.CanCommandUnit(p))return;
                    // Try a sentry first, then interrupt a march or recall
                    // a builder if nobody else can act.
                    // A lone Priest can also target a suspicious visitor.
                    // Anyone able to challenge directly gets first refusal.
                    if(p.Role==UnitRole.Preacher)d+=400;
                    if(p.CommandList!=null)d+=65;
                    if(p.HutOrder!=null && !p.Sheltered)d+=100;
                    if(p.WoodCarrying>0)d+=90;
                    if(p.Sheltered)d+=70;
                    if(p==leader)d+=80;
                    else if(p.Role==UnitRole.Brave)d+=12;
                    if(d>=best || !sim.CanReachCell(p,x,z))return;
                    best=d;
                    closest=p;
                }
                foreach(var person in ours)Consider(person);
                Consider(leader);
                return closest;
            }

            // On an otherwise empty front a figure in our colours who
            // isn't in our roster is worth checking. Send a real scout.
            // The existing local challenge still has to succeed.
            private void CheckOutliers()
            {
                if(Raids<3 || !Rival(opponent) || !seen[(int)opponent].Exposed)return;
                foreach(var p in others)
                {
                    if(!p.IsAlive || p.IsDying || p.IsDrowning || p.IsInvisible || p.IsInsideHut ||
                        p.IsAirborne || p.Boat!=null || p.IsGhost || p.IsMoving || p.DisplayTribe!=seat ||
                        sim.Allied(seat,p.Tribe) || NearPatrol(p))continue;
                    int x=GridRoutes.Nearest(p.X,design.Size),z=GridRoutes.Nearest(p.Z,design.Size);
                    SimUnit scout=null;
                    float best=float.MaxValue;
                    foreach(var q in ours)
                    {
                        if(q.KeepsDestination(x,z))return;
                        if(!Free(q) || q.IsInsideHut || q.Role==UnitRole.Spy)continue;
                        float d=sim.DistanceSquared(q,p);
                        if(d>=best || !sim.CanReachCell(q,x,z))continue;
                        best=d;scout=q;
                    }
                    if(scout!=null && sim.OrderMove(scout,x,z))return;
                }
            }

            private void CheckVisitors()
            {
                for(int i=visits.Count-1;i>=0;i--)
                    if(!visits[i].Visitor.IsAlive || turn-visits[i].LastSeen>72)visits.RemoveAt(i);
                foreach(var p in others)
                {
                    if(!p.IsDisguised || !p.IsAlive || p.IsDying || p.IsInvisible || p.IsInsideHut ||
                       p.IsDrowning || p.IsGhost || p.IsAirborne || p.Boat!=null ||
                       !Rival(p.Tribe))continue;
                    // A field patrol only notices close contact. A guarded
                    // village has a wider view, including its outlying huts.
                    bool village=InVillage(p);
                    if(!village && !NearPatrol(p))continue;
                    Visit visit=null;
                    foreach(var record in visits)
                        if(record.Visitor==p){visit=record;break;}
                    if(visit==null)
                    {
                        visit=new Visit{Visitor=p};
                        visits.Add(visit);
                    }
                    visit.LastSeen=turn;
                    if(visit.Checked && !visit.Challenge)continue;
                    var sentry=Inspector(p,village ? 64 : 16);
                    if(sentry==null)continue;
                    if(!visit.Checked)
                    {
                        visit.Checked=true;
                        visit.Challenge=ChallengeVisitor();
                        sim.SpyInspected?.Invoke(seat,visit.Challenge);
                    }
                    // The normal right-click resolves the disguise. No
                    // remote reveal and no bonus damage if it succeeds.
                    if(!visit.Challenge)continue;
                    if(sentry.IsInsideHut && !sim.ReleaseSettlementOccupant(sentry.Residence,sentry))continue;
                    // A Priest must get close enough to preach. The
                    // ordinary sermon does the revealing once in range.
                    if(sim.OrderAttack(sentry,p) && !p.IsDisguised)visits.Remove(visit);
                }
            }
        }
    }
}
