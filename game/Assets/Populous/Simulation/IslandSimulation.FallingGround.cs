using System;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal int LastFootAltitude=-1, LastForcedStep=-1;
        internal float LastFootX,LastFootZ;
        internal bool WalkedOnLastTurn,FallingWithGround;
        internal bool HasOldFooting => LastFootAltitude>=0 && X==LastFootX && Z==LastFootZ;
        internal bool CanLoseFooting => IsAlive && !IsAirborne && !GroundShoved && !IsDrowning &&
            Boat==null && !IsInsideHut && !Imprisoned && AngelCarrier==null;
    }

    public sealed partial class IslandSimulation
    {
        private uint sampledFootingRevision;

        private void RememberFooting()
        {
            if (world is not ICellNavigation map || !map.UsesCellHeights) return;
            bool changed=sampledFootingRevision!=map.FootingRevision;
            sampledFootingRevision=map.FootingRevision;
            Remember(Shaman);
            foreach (var person in braves) Remember(person);
            foreach (var person in enemies) Remember(person);
            foreach (var wild in wildmen) Remember(wild.Body);

            void Remember(SimUnit person)
            {
                if (!person.CanLoseFooting)
                {
                    person.LastFootAltitude=-1;
                    return;
                }
                bool moved=person.LastFootX!=person.X || person.LastFootZ!=person.Z;
                person.WalkedOnLastTurn=person.LastFootAltitude>=0 && moved;
                if (moved || changed || person.LastFootAltitude<0)
                    person.LastFootAltitude=TerrainSurface.SpellAltitude(world,person.X,person.Z);
                person.LastFootX=person.X;
                person.LastFootZ=person.Z;
            }
        }

        private void AdvanceFallingGround()
        {
            if (world is not ICellNavigation map || !map.UsesCellHeights) return;
            if (sampledFootingRevision!=map.FootingRevision)
            {
                TryDrop(Shaman);
                foreach (var person in braves) TryDrop(person);
                foreach (var person in enemies) TryDrop(person);
                foreach (var wild in wildmen) TryDrop(wild.Body);
            }
            for (int i=blastThrows.Count-1;i>=0;i--)
            {
                var body=blastThrows[i];
                if (!body.GroundDrop) continue;
                var person=body.Unit;
                if (!person.FallingWithGround || !person.IsAlive || person.Boat!=null || person.IsInsideHut || person.IsDrowning)
                {
                    if (person.FallingWithGround) person.ClearAirMotion();
                    blastThrows.RemoveAt(i);
                    continue;
                }

                // An ordinary walker coasts through the gap, retaining the walking or
                // burning pose. Walking and wading resume on the turn after touchdown.
                int previous=body.Altitude;
                body.SpeedX=Friction(body.SpeedX,2);
                body.SpeedZ=Friction(body.SpeedZ,2);
                person.X=GridRoutes.Wrap(person.X+body.SpeedX/512f,world.Size);
                person.Z=GridRoutes.Wrap(person.Z+body.SpeedZ/512f,world.Size);
                body.SpeedY=Math.Max(-512,body.SpeedY-32);
                int ground=TerrainSurface.SpellAltitude(world,person.X,person.Z);
                body.Altitude=Math.Max(ground,previous+body.SpeedY);
                body.DrawStepY=body.Altitude-previous;
                person.AirHeight=body.Altitude-ground;
                person.LastForcedStep=TickNumber;
                if (person.AirHeight>0)
                {
                    person.IsAirborne=true;
                    continue;
                }
                person.ClearAirMotion();
                blastThrows.RemoveAt(i);
            }

            void TryDrop(SimUnit person)
            {
                if (!person.HasOldFooting || !person.CanLoseFooting) return;
                if (person.LastFootAltitude-TerrainSurface.SpellAltitude(world,person.X,person.Z)<=32) return;
                foreach (var flight in blastThrows)
                    if (flight.Unit==person) return;

                person.FallingWithGround=true;
                blastThrows.Add(new BlastThrow{
                    Unit=person,Altitude=person.LastFootAltitude,LaunchTurn=TickNumber,PulseTurn=-1,GroundDrop=true,
                    SpeedX=person.WalkedOnLastTurn ? person.GroundVelocityX : 0,
                    SpeedZ=person.WalkedOnLastTurn ? person.GroundVelocityZ : 0
                });
            }
        }
    }
}
