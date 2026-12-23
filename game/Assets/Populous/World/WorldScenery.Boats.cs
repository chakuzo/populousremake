using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        private readonly Dictionary<SimBoat,MeshCollider> hulls = new Dictionary<SimBoat,MeshCollider>();
        private readonly Mesh[] vehicleMeshes=new Mesh[2];
        private readonly Dictionary<SimBoat,Tribe> vesselPaint=new();
        private Mesh Shipwright(SimBoat hull)
        {
            int tribe=Banner((int)hull.Tribe);
            return Art((hull.IsBalloon ? 1350:1300)+tribe,sceneryResources,c=>c.Vessel(hull.IsBalloon,tribe));
        }

        internal void SetBoats(IReadOnlyList<SimBoat> boats,Vector2 focus,WorldLandscape landscape,int turn,float fraction)
        {
            foreach (var boat in boats)
            {
                if (boat.Gone)
                {
                    if (hulls.TryGetValue(boat,out var lost)) lost.gameObject.SetActive(false);
                    continue;
                }
                if (!hulls.TryGetValue(boat,out var solid))
                {
                    int index=boat.IsBalloon ? 1 : 0;
                    string name=boat.IsBalloon ? "balloon" : "boat";
                    var boatMesh=IslandHud.Modern ? Shipwright(boat) : vehicleMeshes[index];
                    vesselPaint[boat]=boat.Tribe;
                    if (boatMesh==null)
                    {
                        // EE Draw143 (boat) and Draw144 (balloon) have a +38 offset into bank zero.
                        boatMesh=ReadMesh(181+index,objectBank,faceBank,pointBank);
                        boatMesh.name=$"Original {name}";
                        vehicleMeshes[index]=boatMesh;
                        sceneryResources.Add(boatMesh);
                    }
                    var hull = new GameObject($"{boat.Tribe} {name}");
                    hull.transform.SetParent(sceneryParent,false);
                    hull.AddComponent<MeshFilter>().sharedMesh=boatMesh;
                    hull.AddComponent<MeshRenderer>().sharedMaterial=IslandHud.Modern?mobilePaint:VillagePaint;
                    solid=hull.AddComponent<MeshCollider>();
                    solid.sharedMesh=boatMesh;
                    hulls.Add(boat,solid);
                }
                if (IslandHud.Modern)
                {
                    if (vesselPaint[boat]!=boat.Tribe)
                    {
                        solid.sharedMesh=solid.GetComponent<MeshFilter>().sharedMesh=Shipwright(boat);
                        vesselPaint[boat]=boat.Tribe;
                    }
                    var frame=landscape.Crossing(boat,fraction,turn+fraction,focus).Frame;
                    if(solid.transform.position==frame.position && solid.transform.rotation==frame.rotation)continue;
                    solid.transform.SetPositionAndRotation(frame.position,frame.rotation);
                    colliderPositionsChanged=true;
                    continue;
                }
                float x=WorldMap.Near(boat.PreviousX + GridRoutes.Delta(boat.PreviousX,boat.X,WorldMap.Width)*fraction,focus.x);
                float z=WorldMap.Near(boat.PreviousZ + GridRoutes.Delta(boat.PreviousZ,boat.Z,WorldMap.Width)*fraction,focus.y);
                float lift=Mathf.Lerp(boat.PreviousAirHeight,boat.AirHeight,fraction)*WorldMap.HeightScale;
                var at=new Vector3(x,landscape.DisplayHeight(x,z)+lift,z);
                var rotation=Quaternion.Euler(0,Mathf.Atan2(boat.FacingX,boat.FacingZ)*Mathf.Rad2Deg,0);
                if (solid.transform.position==at && solid.transform.rotation==rotation) continue;
                solid.transform.SetPositionAndRotation(at,rotation);
                colliderPositionsChanged=true;
            }
        }

        internal bool TryVesselAnchor(SimBoat vessel,out Vector3 world,bool centre=false)
        {
            world=default;
            if (!hulls.TryGetValue(vessel,out var collider) || !collider.gameObject.activeSelf) return false;
            var bounds=collider.sharedMesh.bounds;
            world=collider.transform.TransformPoint(centre ? bounds.center :
                new Vector3(bounds.center.x,bounds.max.y,bounds.center.z));
            return true;
        }

        internal bool TryPickBoat(Ray ray,out SimBoat boat,out float distance)
        {
            if (colliderPositionsChanged) { Physics.SyncTransforms(); colliderPositionsChanged=false; }
            boat=null;
            distance=150;
            foreach (var pair in hulls)
            {
                if (pair.Key.Life<=0 || !pair.Value.Raycast(ray,out var hit,distance)) continue;
                boat=pair.Key;
                distance=hit.distance;
            }
            return boat!=null;
        }
    }

    public sealed partial class WorldLandscape
    {
        internal bool TryVesselAnchor(SimBoat vessel,out Vector3 world,bool centre=false) =>
            scenery.TryVesselAnchor(vessel,out world,centre);
        internal bool TryPickBoat(Ray ray,out SimBoat boat) => scenery.TryPickBoat(ray,out boat,out _);
    }
}
