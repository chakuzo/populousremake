using System;
using System.IO;

namespace PopulousRemake
{
    internal sealed class MarkerPatrol
    {
        internal readonly Tribe Tribe;
        internal readonly int First,Second;
        internal readonly int[] People;

        internal MarkerPatrol(Tribe tribe,int first,int second,int[] people)
        {
            Tribe=tribe; First=first; Second=second; People=people;
        }
    }

    internal sealed partial class InfernoOpening
    {
        internal readonly MarkerPatrol[] Patrols=new MarkerPatrol[10];
        internal int PatrolPhase, PatrolThreshold, LargePatrolThreshold;
        internal UnitRole PatrolRole;

        internal void ReadPatrols(byte[] program)
        {
            int Word(int n)=>BitConverter.ToUInt16(program,2*n);
            bool Matches(int w,int kind,int value) => Word(w)<512 &&
                BitConverter.ToInt32(program,8192+8*Word(w))==kind && BitConverter.ToInt32(program,8196+8*Word(w))==value;
            int Field(int w,int kind)
            {
                int f=Word(w);
                if (f>=512 || BitConverter.ToInt32(program,8192+8*f)!=kind)
                    throw new InvalidDataException("Unrecognised field in an Inferno marker patrol.");
                return BitConverter.ToInt32(program,8196+8*f);
            }
            for (int w=1;w<4080 && Word(w)!=1019;w++)
            {
                if (Word(w)==1091)
                {
                    int id=Field(w+1,0);
                    if (id<=0 || id>=Patrols.Length) throw new InvalidDataException("Unexpected marker entry number.");
                    Patrols[id]=new MarkerPatrol(Owner,Field(w+2,0),Field(w+3,0),
                        new[]{Field(w+4,0),Field(w+5,0),Field(w+6,0),Field(w+7,0)});
                }
                if (Word(w)==1000 && Word(w+1)==1020 && Word(w+2)==1012 && Word(w+5)==1014 &&
                    Word(w+9)==1006 && Word(w+10)==1092 && Matches(w+11,0,1))
                {
                    PatrolThreshold=Field(w+4,0);
                    PatrolRole=Field(w+3,2) switch {1147=>UnitRole.Warrior,1150=>UnitRole.Firewarrior,
                        _=>throw new InvalidDataException("Unknown marker patrol role.")};
                }
                if (Word(w)==1000 && Word(w+1)==1012 && Word(w+4)==1003 && Word(w+5)==1007 &&
                    Matches(w+6,1,6) && Matches(w+7,0,3)) LargePatrolThreshold=Field(w+3,0);
            }
            if (Patrols[1]==null || PatrolThreshold<=0 || LargePatrolThreshold<=PatrolThreshold)
                throw new InvalidDataException("Missing Inferno marker patrol orders.");
        }
    }

    public sealed partial class SimUnit
    {
        internal MarkerPatrol Patrol;
        internal bool PatrolReturning;
        internal int NextPatrolLook;
    }

    public sealed partial class IslandSimulation
    {
        private static readonly UnitRole[] patrolRoles={UnitRole.Brave,UnitRole.Warrior,UnitRole.Firewarrior,UnitRole.Preacher};
        internal int MarkerPatrolOrders { get; private set; }

        private void AssignMarkerPatrols(InfernoOpening plan)
        {
            int warriors=0,gate=0;
            foreach (var person in enemies)
            {
                if (person.Tribe!=plan.Owner || person.IsGhost || !person.IsAlive) continue;
                if (person.Role==UnitRole.Warrior) warriors++;
                if (person.Role==plan.PatrolRole) gate++;
            }
            int first;
            switch (plan.PatrolPhase)
            {
                case 0:
                    if (gate<=plan.PatrolThreshold) return;
                    first=1;plan.PatrolPhase=1;break;
                case 1:
                    if (gate<=plan.PatrolThreshold) return;
                    first=3;plan.PatrolPhase=gate>plan.LargePatrolThreshold ? 3 : 0;break;
                case 3:
                    first=5;plan.PatrolPhase=4;break;
                default:
                    first=7;plan.PatrolPhase=warriors<plan.LargePatrolThreshold ? 0 : 3;break;
            }
            StaffPatrol(plan,plan.Patrols[first]);
            StaffPatrol(plan,plan.Patrols[first+1]);
            if ((first==1 || first==5) && plan.Patrols[9]!=null) StaffPatrol(plan,plan.Patrols[9]);
        }

        private void StaffPatrol(InfernoOpening plan,MarkerPatrol patrol)
        {
            var start=plan.Marker(patrol.First);
            var end=plan.Marker(patrol.Second);
            if (start==end || !TryMoveCell(ref start.x,ref start.z) || !TryMoveCell(ref end.x,ref end.z)) return;
            world.Buildings.Redirect(ref start.x,ref start.z);
            world.Buildings.Redirect(ref end.x,ref end.z);
            if (GridRoutes.Find(world,start.x,start.z,end.x,end.z)==null) return;
            for (int i=0;i<patrolRoles.Length;i++)
            {
                int missing=patrol.People[i];
                if (missing<=0) continue;
                UnitRole role=patrolRoles[i];
                foreach (var person in enemies)
                    if (person.Tribe==plan.Owner && person.IsAlive && person.Role==role &&
                        person.Patrol?.First==patrol.First && person.Patrol.Second==patrol.Second) missing--;
                foreach (var person in enemies)
                {
                    if (missing<=0) break;
                    if (person.Role!=role || person.Patrol!=null || !AvailableSoldier(person,plan.Owner) ||
                        !CanAttend(person) || person.HasPreachOrder || person.SermonStart>=0 || person.HutOrder!=null ||
                        person.GuardStation!=null || OnDakiniSortie(person) || plan.VeilParty.Contains(person) ||
                        !CanReachCell(person,start.x,start.z)) continue;
                    ClearCurrentOrder(person);
                    person.Patrol=patrol;
                    person.PatrolReturning=false;
                    person.NextPatrolLook=TickNumber+2;
                    SetMoveGoal(person,start.x,start.z);
                    MarkerPatrolOrders++;
                    missing--;
                }
            }
        }

        private void AdvanceMarkerPatrols()
        {
            if ((TickNumber&1)!=0) return;
            foreach (var person in enemies)
            {
                var patrol=person.Patrol;
                if (patrol==null) continue;
                if (person.Tribe!=patrol.Tribe || !person.IsAlive || person.IsGhost)
                {
                    person.Patrol=null;
                    continue;
                }
                if (!CanAttend(person) || person.HasAttackOrder || person.ListeningTo!=null ||
                    person.SermonStart>=0 || person.IsInsideHut || person.Boat!=null) continue;
                if (person.Role!=UnitRole.Preacher && TickNumber>=person.NextPatrolLook)
                {
                    var intruder=SentryTarget(person,3.5f);
                    if (intruder!=null)
                    {
                        if (Reachable(person,intruder) && OrderTribalAttack(person,intruder))
                        {
                            person.Patrol=patrol;
                            continue;
                        }
                        person.NextPatrolLook=TickNumber+32;
                    }
                }
                var plan=computerOpenings[(int)person.Tribe-1];
                var point=plan.Marker(person.PatrolReturning ? patrol.Second : patrol.First);
                world.Buildings.Redirect(ref point.x,ref point.z);
                if (CellDistance(person.X,person.Z,point.x,point.z)<.25f)
                {
                    person.PatrolReturning=!person.PatrolReturning;
                    point=plan.Marker(person.PatrolReturning ? patrol.Second : patrol.First);
                    world.Buildings.Redirect(ref point.x,ref point.z);
                }
                SetMoveGoal(person,point.x,point.z);
            }
        }
    }
}
