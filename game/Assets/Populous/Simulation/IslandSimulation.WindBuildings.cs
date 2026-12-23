namespace PopulousRemake
{
    internal sealed partial class DakiniBuilding
    {
        private (SpellHazard gust,int turn)[] lifted;
        internal SpellHazard LiftedBy(int stage,int turn) =>
            lifted!=null && (uint)stage<5 && lifted[stage].turn==turn ? lifted[stage].gust : null;

        private int stress, lastGust=-1000;
        internal void Scour(SpellHazard gust,int turn,bool core)
        {
            int gap=turn-lastGust;
            lastGust=turn;
            stress=System.Math.Max(0,stress-System.Math.Max(0,gap-2));
            stress+=core ? 3 : 1;
            if(stress<8)return;
            stress-=8;
            StripInWind(gust,turn,gust.Cast.Owner);
        }

        internal void StripInWind(SpellHazard gust,int turn,Tribe? owner=null)
        {
            int before=Stage;
            LoseWood(turn,owner);
            // A single load can remove multiple visible layers. The roof
            // below the crest and the posts below a wall must also leave.
            int after=Destroyed ? -1 : Stage;
            for(int layer=before;layer>after;layer--)
            {
                lifted??=new (SpellHazard,int)[5];
                lifted[layer]=(gust,turn);
                stageLossTurns[layer]=turn;
            }
        }

        internal (int x,int z) EntityCell(int size)
        {
            // The map-who entry for a specialist school or vehicle hut can lie in
            // the next cell. The four tribes use different Spy and Firewarrior meshes.
            (int x,int z) offset=Model switch
            {
                6 => (Owner==Tribe.Blue ? 0 : 1,Owner==Tribe.Chumara ? 1 : 0),
                8 => (Owner==Tribe.Matak ? 1 : 0,-1),
                13 or 14 => (0,1),
                15 or 16 => (-1,0),
                _ => (0,0)
            };
            int pivot=Model==6 ? 1 : 0;
            offset=(Settlement?.Orientation ?? 0) switch
            {
                1 => (offset.z,pivot-offset.x),
                2 => (pivot-offset.x,pivot-offset.z),
                3 => (pivot-offset.z,offset.x),
                _ => offset
            };
            return (GridRoutes.Wrap(X+offset.x,size),GridRoutes.Wrap(Z+offset.z,size));
        }
    }

    public sealed partial class IslandSimulation
    {
        internal event System.Action<DakiniBuilding,int> WindLayerLost;

        private void DamageWindBuilding(SpellHazard wind)
        {
            // A moving funnel crosses a roof over several turns. Count exposure
            // on the structure, even as the eye crosses a seam in its footprint.
            foreach(var wall in raisedBuildings)
            {
                if(wall.Destroyed || wall.IsPrison || wall.IsMarkedPlan)continue;
                float distance=CellDistance(wind.X,wind.Z,wall.X,wall.Z);
                float radius=wall.Model==4 ? 1.12f : wall.Model is 1 or 2 or 3 ? 1.67f : 2.1f;
                if(distance>radius*radius)continue;
                int stage=wall.Stage;
                wall.Scour(wind,TickNumber,distance<radius*radius*.58f);
                if(wall.Destroyed || wall.Stage<stage)WindLayerLost?.Invoke(wall,stage);
            }
        }
    }
}
