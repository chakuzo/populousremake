using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // The simulation moves a unit in discrete segments. Join those segments
    // with the incoming velocity and let a kneeling character get a knee
    // underneath them before transferring weight onto the first stride.
    internal struct GroundStride
    {
        private int stamp;
        private Vector2 velocity, incoming, departure;
        private float departureTurn;
        private bool walking, kneeling;
        private SimUnit actor;

        internal void Apply(SimUnit person,Vector2 start,int tick,float alpha,ref Vector2 position)
        {
            if(!person.IsAlive || person.IsAirborne || person.IsDrowning || person.InCombat ||
                person.IsInsideHut || person.Boat!=null || person.GroundShoved)
            {
                this=default;
                return;
            }
            Vector2 target=new(WorldMap.Near(person.X,start.x),WorldMap.Near(person.Z,start.y));
            var step=target-start;
            if(actor!=person || stamp>tick || tick-stamp>1 || step.sqrMagnitude>.123f)
            {
                this=default;
                actor=person;
                stamp=tick;
                velocity=incoming=step;
                walking=step.sqrMagnitude>1e-6f;
                kneeling=person.IsPrayingToShaman;
                return;
            }

            if(stamp!=tick)
            {
                stamp=tick;
                bool moving=step.sqrMagnitude>1e-6f;
                incoming=walking?velocity:step;
                if(!walking && moving)
                {
                    departureTurn=tick;
                    departure=Vector2.ClampMagnitude(step*(kneeling?.89f:.32f),kneeling?.118f:.046f);
                }
                else if(!moving)departure=Vector2.zero;
                walking=moving;
                velocity=step;
                kneeling=person.IsPrayingToShaman;
            }
            if(!walking)return;

            // Bound deviation around a corner so the path never cuts across
            // a new obstacle. Both ends meet the simulated ground exactly.
            float stop=1-alpha;
            Vector2 tangent=Vector2.ClampMagnitude(incoming-step,step.magnitude);
            position+=tangent*(alpha*stop*stop);
            if(!person.IsMoving)position+=step*(alpha*alpha*stop);
            if(departure==Vector2.zero)return;
            float age=(tick-departureTurn)+alpha;
            if(age>6.2f){departure=Vector2.zero;return;}
            float push=Clamp01(age*.5f);
            push*=2-push;
            float recovery=1-SmoothStep(0,1,InverseLerp(.98f,6.2f,age));
            position-=departure*(push*recovery*(person.IsMoving ? 1:stop));
        }
    }
}
