using System;
using System.Collections.Generic;
using System.IO;

namespace PopulousRemake
{
    internal sealed partial class InfernoOpening
    {
        internal readonly int[] PreachingMarkers = new int[3];
        internal int AlarmMarker, AlarmRadius, NextTempleRecruit;
        internal bool RetreatWhenBaseAttacked;
        internal int AlarmMarchTurn=-1, AlarmReturnTurn=-1, AlarmShots;
        internal bool AtAlarmTower, OpeningShamanMayLeave;
        internal readonly int[] AlarmSpells=new int[3];
        internal readonly List<SimUnit> HomeGuards = new();

        internal void ReadVillageOrders(byte[] script)
        {
            int Word(int at) => BitConverter.ToUInt16(script,2*at);
            int Number(int word)
            {
                int field = Word(word);
                if (field >= 512 || BitConverter.ToInt32(script,8192+8*field) != 0)
                    throw new InvalidDataException("Invalid Inferno marker field.");
                return BitConverter.ToInt32(script,8196+8*field);
            }
            // The three profiles share three consecutive DO PREACH_AT_MARKER statements
            // followed by COUNT_PEOPLE_IN_MARKER BLUE, with different map marker fields.
            for (int w=0; w<4096-17; w++)
            {
                if (Word(w)!=1006 || Word(w+1)!=1074 || Word(w+3)!=1006 || Word(w+4)!=1074 ||
                    Word(w+6)!=1006 || Word(w+7)!=1074 || Word(w+11)!=1006 ||
                    Word(w+12)!=1068 || Word(w+13)!=1118) continue;
                for (int i=0; i<3; i++) PreachingMarkers[i]=Number(w+3*i+2);
                AlarmMarker=Number(w+14);
                AlarmRadius=Number(w+15);
                ReadAlarmOrders(script);
                return;
            }
            throw new InvalidDataException("Missing Inferno village preaching and alarm orders.");
        }

        private void ReadAlarmOrders(byte[] script)
        {
            int Word(int word) => BitConverter.ToUInt16(script,2*word);
            int Kind(int field) => field<512 ? BitConverter.ToInt32(script,8192+8*field) : -1;
            int Value(int field) => BitConverter.ToInt32(script,8196+8*field);
            bool awayRead=false;
            for (int w=1;w<4086 && Word(w)!=1019;w++)
            {
                if (Word(w)==1007 && Kind(Word(w+1))==2 && Kind(Word(w+2))==0 && Value(Word(w+1))==1029)
                    RetreatWhenBaseAttacked=Value(Word(w+2))!=0;
                if (!awayRead && Word(w)==1007 && Kind(Word(w+1))==2 && Value(Word(w+1))==1019 && Kind(Word(w+2))==0)
                {
                    OpeningShamanMayLeave=Value(Word(w+2))>0;
                    awayRead=true;
                }
                if (Word(w)!=1059 || Word(w+1)!=1118 || Kind(Word(w+2))!=0 || Value(Word(w+2))!=0 ||
                    Word(w+3)!=1070 || Kind(Word(w+4))!=0 || Value(Word(w+4))!=AlarmMarker || Word(w+9)!=1078) continue;
                for (int i=0;i<AlarmSpells.Length;i++)
                {
                    int field=Word(w+6+i);
                    if (Kind(field)!=2) throw new InvalidDataException("Expected an alarm spell in the Inferno attack order.");
                    AlarmSpells[i]=Value(field)-1183;
                }
                if (!awayRead) throw new InvalidDataException("Missing opening Shaman assignment.");
                return;
            }
            throw new InvalidDataException("Missing Inferno home-marker attack order.");
        }
    }

    public sealed partial class IslandSimulation
    {
        internal int RivalPreachingOrders { get; private set; }
        internal int RivalGuardOrders { get; private set; }

        private void ReinforceTemple(InfernoOpening plan)
        {
            if (TickNumber<plan.NextTempleRecruit) return;
            var site=dwellings.Find(s=>s.Tribe==plan.Owner && s.Model==5 && !s.Complete && (s.Walls==null || !s.Walls.Destroyed && s.RepairLossTurn>=s.CompletedTurn));
            if (site==null || site.WorkerCount<2 || site.WorkerCount>=16) return;
            // EE starts with two. Idle local Braves join the original shape in small
            // groups as other jobs release them. The opening camp still needs workers.
            int free=0;
            SimUnit first=null,second=null;
            float nearest=145, nextNearest=145;
            foreach (var p in enemies)
            {
                if (p.Tribe!=plan.Owner || !IsUnassignedBrave(p) || p.Residence!=null) continue;
                free++;
                float distance=CellDistance(p.X,p.Z,site.X,site.Z);
                if (distance<nearest)
                {
                    second=first; nextNearest=nearest;
                    first=p; nearest=distance;
                }
                else if (distance<nextNearest)
                {
                    second=p; nextNearest=distance;
                }
            }
            if (free>2 && first!=null && OrderBuild(first,site))
            {
                if (free>3 && second!=null) OrderBuild(second,site);
                plan.NextTempleRecruit=TickNumber+128;
            }
        }

        // COUNT_PEOPLE_IN_MARKER checks both wrapped cell indices against the authored radius.
        // Standing on the triangular slope of a border cell still counts its full tile.
        internal bool InsideScriptMarker((int x,int z) marker,int radius,float x,float z)
        {
            int px=GridRoutes.Nearest(x,world.Size),pz=GridRoutes.Nearest(z,world.Size);
            return Math.Abs(GridRoutes.Delta(marker.x,px,world.Size))<=radius &&
                Math.Abs(GridRoutes.Delta(marker.z,pz,world.Size))<=radius;
        }

        private int PeopleInMarker(Tribe tribe,(int x,int z) marker,int radius)
        {
            // COUNT_PEOPLE_IN_MARKER includes Ghost Army copies and invisible people.
            // The CP's separate population and role counters only include real people.
            var group=tribe==Tribe.Blue ? braves : enemies;
            int count=tribe==Tribe.Blue && Shaman.IsAlive && InsideScriptMarker(marker,radius,Shaman.X,Shaman.Z) ? 1 : 0;
            foreach (var p in group)
                if (p.Tribe==tribe && p.IsAlive && InsideScriptMarker(marker,radius,p.X,p.Z)) count++;
            return count;
        }

        private void AdvanceVillageOrders(InfernoOpening plan)
        {
            var (x,z)=plan.Marker(plan.AlarmMarker);
            int blue=PeopleInMarker(Tribe.Blue,(x,z),plan.AlarmRadius);
            int priests=0,population=0;
            SimUnit shaman=null;
            foreach (var person in enemies)
            {
                if (person.Tribe!=plan.Owner || !person.IsAlive || person.IsGhost) continue;
                population++;
                if (person.Role==UnitRole.Preacher) priests++;
                if (person.Role==UnitRole.Shaman) shaman=person;
            }
            if (priests>3) StationPreachers(plan);
            if (blue>8 && population<20)
            {
                RallySmallTribe(plan.Owner,x,z);
                return;
            }
            if (shaman==null) return;
            if (blue>8 && plan.OpeningShamanMayLeave && plan.AlarmMarchTurn<0 && !plan.Assaulting)
            {
                // CP023 allows its Shaman to leave the defence point. Original red marched
                // two turns after the count, assembled at its tower and visited marker 12.
                plan.AlarmMarchTurn=TickNumber+2;
                plan.AlarmReturnTurn=-1;
                plan.AtAlarmTower=false;
                plan.AlarmShots=0;
            }
            int wanted = blue>8 ? priests : plan.Owner==Tribe.Chumara && population<8 ? population : 0;
            plan.HomeGuards.RemoveAll(p=>p.GuardedShaman!=shaman || !p.IsAlive || p.Tribe!=plan.Owner);
            if (wanted==0)
            {
                if (blue==0 && plan.HomeGuards.Count>0)
                {
                    ReleaseShamanGuards(shaman);
                    plan.HomeGuards.Clear();
                }
                return;
            }
            // DEFEND_SHAMEN takes a headcount. EE used idle Firewarriors and a Brave
            // for Red, Braves and a Preacher for Green and Spies for Yellow.
            var eligible=new List<SimUnit>();
            foreach (var person in enemies)
            {
                if (person.Tribe!=plan.Owner || person.Role==UnitRole.Shaman || !CanAttend(person) || CommittedToEncounter(person) ||
                    person.IsGhost || person.GuardedShaman!=null || person.HasAttackOrder ||
                    person.HutOrder!=null || person.HasPreachOrder || person.SabotageTarget!=null || person.ArsonWood!=null ||
                    person.Boat!=null || person.BoardingBoat!=null || OnDakiniSortie(person)) continue;
                eligible.Add(person);
            }
            int Rank(SimUnit person) => plan.Owner switch
            {
                Tribe.Dakini when person.Role==UnitRole.Firewarrior => 0,
                Tribe.Chumara when person.Role==UnitRole.Spy => 0,
                Tribe.Matak when person.Role is UnitRole.Brave or UnitRole.Preacher => 0,
                _ => 1
            };
            eligible.Sort((a,b)=>
            {
                int ranks=Rank(a).CompareTo(Rank(b));
                return ranks!=0 ? ranks : DistanceSquared(shaman,a).CompareTo(DistanceSquared(shaman,b));
            });
            foreach (var person in eligible)
            {
                if (plan.HomeGuards.Count>=wanted) break;
                if (!OrderGuardShaman(person,shaman)) continue;
                plan.HomeGuards.Add(person);
                RivalGuardOrders++;
            }
        }

        private bool AdvanceAlarmMarch(InfernoOpening plan,SimUnit shaman)
        {
            if (plan.AlarmMarchTurn<0) return false;
            if (TickNumber<plan.AlarmMarchTurn) return true;
            if (plan.AtAlarmTower && plan.AlarmShots<plan.AlarmSpells.Length && TryCastAlarmSpell(plan,shaman)) return true;
            if (plan.AlarmReturnTurn>=0)
            {
                if (TickNumber<plan.AlarmReturnTurn) return true;
                plan.AlarmMarchTurn=-1;
                return false;
            }
            var target=plan.AtAlarmTower ? plan.Marker(plan.AlarmMarker) : (plan.TowerX,plan.TowerZ);
            int x=target.Item1,z=target.Item2;
            world.Buildings.Redirect(ref x,ref z);
            if (CellDistance(shaman.X,shaman.Z,x,z)<1.5f)
            {
                if (plan.AtAlarmTower) plan.AlarmReturnTurn=TickNumber+16;
                else plan.AtAlarmTower=true;
                shaman.Stop();
                return true;
            }
            if (!shaman.KeepsDestination(x,z))
            {
                if (!CanReachCell(shaman,x,z)) { plan.AlarmMarchTurn=-1; return false; }
                SetMoveGoal(shaman,x,z);
            }
            else if (shaman.IsWaitingForRoute && TickNumber-plan.AlarmMarchTurn>256)
            {
                plan.AlarmMarchTurn=-1;
                shaman.Stop();
                return false;
            }
            return true;
        }

        private bool TryCastAlarmSpell(InfernoOpening plan,SimUnit shaman)
        {
            int model=plan.AlarmSpells[plan.AlarmShots];
            if (plan.Mana<SpellCost(model)) return false;
            var home=plan.Marker(plan.AlarmMarker);
            SimUnit nearest=null;
            float distance=float.MaxValue;
            for (int i=-1;i<ActiveBraveCount;i++)
            {
                var target=i<0 ? Shaman : braves[i];
                if (!target.IsAlive || target.IsGhost || target.IsInvisible || target.DisplayTribe==plan.Owner ||
                    target.IsInsideHut || target.Boat!=null || !InsideScriptMarker(home,plan.AlarmRadius,target.X,target.Z) ||
                    !RivalSpellInRange(shaman,model,target.X,target.Z)) continue;
                float d=DistanceSquared(shaman,target);
                if (d>=distance) continue;
                distance=d;
                nearest=target;
            }
            if (nearest==null || !CastRivalSpell(plan,shaman,model,nearest.X,nearest.Z)) return false;
            plan.AlarmShots++;
            return true;
        }

        private void StationPreachers(InfernoOpening plan)
        {
            foreach (int marker in plan.PreachingMarkers)
            {
                var (x,z)=plan.Marker(marker);
                if (!TryMoveCell(ref x,ref z)) continue;
                world.Buildings.Redirect(ref x,ref z);
                SimUnit closest=null;
                float distance=float.MaxValue;
                foreach (var person in enemies)
                {
                    if (person.Tribe!=plan.Owner || person.Role!=UnitRole.Preacher || !person.IsAlive || person.IsGhost) continue;
                    if (person.HasPreachOrder && person.SermonX==x && person.SermonZ==z)
                    {
                        closest=null;
                        break;
                    }
                    if (!AvailableSoldier(person,plan.Owner) || !CanAttend(person) ||
                        person.HasPreachOrder || person.SermonStart>=0 || person.HutOrder!=null || OnDakiniSortie(person)) continue;
                    float d=CellDistance(person.X,person.Z,x,z);
                    if (d<distance) { distance=d;closest=person; }
                }
                if (closest!=null && OrderPreach(closest,x,z)) RivalPreachingOrders++;
            }
        }
    }
}
