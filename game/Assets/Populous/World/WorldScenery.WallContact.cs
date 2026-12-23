using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        // The address used for orders can be a corner of the foundation.
        // Use the actual pivot of an authored building and the same plan
        // displacement as the builder for newly founded settlements.
        internal Vector2 WallPivot(DakiniBuilding wall)
        {
            if(wall.Settlement!=null)
            {
                var hut=wall.Settlement.Construction;
                var offset=HousePivot(hut.PlanModel,hut.Orientation)+
                    Quaternion.Euler(0,hut.Orientation*90f,0)*WallOutline.Origin(wall.Model);
                return new Vector2(hut.X+offset.x,hut.Z+offset.z);
            }
            if(dakiniViews.TryGetValue(new Vector2Int(wall.X,wall.Z),out var view))
            {
                var p=view.Filter.transform.position;
                return new Vector2(WorldMap.Near(p.x,wall.X),WorldMap.Near(p.z,wall.Z));
            }
            return new Vector2(wall.X,wall.Z);
        }

        // The spell arc should hit the first post, pane or block which the
        // attacker can reach. Ignore cutaways used for the player's camera.
        internal Vector3 StrikePoint(DakiniBuilding wall,Vector3 shoulder,Vector3 direction,float reach)
        {
            MeshCollider surface=null;
            if(wall.Settlement!=null)
            {
                foreach(var view in villageSites)
                {
                    if(view.Walls!=wall || view.Site==null)continue;
                    surface=view.WallSurface;
                    break;
                }
            }
            else if(dakiniViews.TryGetValue(new Vector2Int(wall.X,wall.Z),out var site))
                surface=site.Collider;
            if(surface && surface.enabled && surface.sharedMesh)
            {
                if(colliderPositionsChanged)
                {
                    Physics.SyncTransforms();
                    colliderPositionsChanged=false;
                }
                if(surface.Raycast(new Ray(shoulder,direction),out var contact,reach+.18f))
                    return contact.point-direction*.044f;
            }
            return shoulder+direction*reach;
        }
    }

    public sealed partial class WorldLandscape
    {
        internal Vector2 WallPivot(DakiniBuilding wall) => scenery.WallPivot(wall);
        internal Vector3 StrikePoint(DakiniBuilding wall,Vector3 shoulder,Vector3 direction,float reach) =>
            scenery.StrikePoint(wall,shoulder,direction,reach);
    }
}
