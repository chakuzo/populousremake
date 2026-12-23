using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // Combat resolves at the start of a gesture. The number and the bar
    // change together at contact. Death and command eligibility are immediate.
    internal struct HealthReading
    {
        internal int Life;
        internal float Before, Pulse, Hold;
        internal HealthReading(int life)
        {
            Life=life;
            Before=life;
            Pulse=Hold=0;
        }
    }

    public sealed partial class IslandSession
    {
        internal HealthReading HealthOf(SimUnit person) =>
            spellLight ? spellLight.HealthOf(person) : new HealthReading(person.Life);
    }

    internal sealed partial class SunMagic
    {
        private readonly List<(SimUnit person,int amount,int prior,float contact,bool fatal)> blows=new(36);
        private readonly Dictionary<SimUnit,HealthReading> readings=new(36);

        internal HealthReading HealthOf(SimUnit person) =>
            readings.TryGetValue(person,out var entry) ? entry : new HealthReading(person.Life);

        private void RegisterDamage(SimUnit person,int prior,bool melee)
        {
            if(!person.IsAlive && !melee || person.IsGhost || person.Role==UnitRole.Wildman || person.IsInsideHut)return;
            if(person.Tribe!=sim.Viewer && (person.IsInvisible || person.DisplayTribe==sim.Viewer))return;
            float contact=sim.TickNumber;
            if(melee)
            {
                for(int i=exchanges.Count-1;i>=0;i--)
                {
                    var hit=exchanges[i];
                    if(hit.Start!=sim.TickNumber)break;
                    if(hit.Other==person && hit.Damage>0 || hit.Actor==person && hit.Counter>0)
                    {
                        contact=hit.Contact;
                        break;
                    }
                }
            }
            blows.Add((person,prior-person.Life,prior,contact,!person.IsAlive));
        }

        private void ReadHealth()
        {
            readings.Clear();
            for(int i=blows.Count-1;i>=0;i--)
            {
                var (person,amount,prior,contact,fatal)=blows[i];
                float age=(now-contact)/IslandSimulation.TicksPerSecond;
                if(age>=2.2f || fatal && (age>=.35f || person.IsAlive) || !fatal && !person.IsAlive && age>=0)
                {
                    blows.RemoveAt(i);
                    continue;
                }
                if(!readings.TryGetValue(person,out var value))value=new HealthReading(person.Life);
                if(fatal)value.Hold=1-SmoothStep(0,1,InverseLerp(.04f,.35f,age));
                if(age<0)
                {
                    // A healing tick can resolve during a wind-up. Do not
                    // manufacture an overheal while reconstructing the label.
                    int added=Clamp(Max(person.MaxLife,prior)-value.Life,0,amount);
                    value.Life+=added;
                    value.Before+=added;
                }
                else
                {
                    // Keep each hit independent when two blows land close together.
                    value.Before+=amount*(1-SmoothStep(0,1,InverseLerp(.12f,.57f,age)));
                    value.Pulse=Max(value.Pulse,1-InverseLerp(0,.2f,age));
                    if(!fatal)value.Hold=Max(value.Hold,1-SmoothStep(0,1,InverseLerp(1.72f,2.2f,age)));
                }
                readings[person]=value;
            }
        }
    }
}
