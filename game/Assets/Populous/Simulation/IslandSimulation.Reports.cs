using System;

namespace PopulousRemake
{
    // Reports derive from a resolved match action. No player sends presentation
    // messages to the host, and a save or reconnect can rebuild the same history.
    internal enum IslandEvent { Spell, Shaman, Totem, Defeat, Fight, Prayer }

    internal readonly struct IslandReport
    {
        internal readonly IslandEvent Kind;
        internal readonly int Turn,Spell,Mana;
        internal readonly Tribe Owner;
        internal readonly Tribe? Victor;
        internal readonly float X,Z;

        internal IslandReport(IslandEvent kind,int turn,Tribe owner,float x,float z,int spell=0,
            Tribe? victor=null,int mana=0)
        {
            Kind=kind;Turn=turn;Owner=owner;X=x;Z=z;Spell=spell;Victor=victor;Mana=mana;
        }
    }

    public sealed partial class IslandSimulation
    {
        internal event Action<IslandReport> Report;

        private void ReportCast(SimUnit caster,int model,float x,float z)
        {
            if(IsFourTribeMatch && model is not (2 or 17))
                Report?.Invoke(new IslandReport(IslandEvent.Spell,TickNumber,caster.Tribe,x,z,model));
        }
    }
}
