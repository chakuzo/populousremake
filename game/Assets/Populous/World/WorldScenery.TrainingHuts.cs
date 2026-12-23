using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        readonly Mesh[] trainingMeshes = new Mesh[5];
        readonly List<TrainingSiteView> trainingViews = new List<TrainingSiteView>();
        readonly List<TrainingSiteView> villageSites = new();
        readonly Dictionary<(int objectId, int stage), Mesh> villageMeshes = new();
        byte[] objectBank, faceBank, pointBank;
        Transform sceneryParent;
        Material hutMaterial, trainingMarker;
        List<Object> sceneryResources;

        void LoadTrainingHutArt(Transform parent, Material surface, List<Object> resources,
                                byte[] objects, byte[] faces, byte[] points)
        {
            sceneryParent = parent;
            objectBank = objects;
            faceBank = faces;
            pointBank = points;
            sceneryResources = resources;
            hutMaterial = surface;
            trainingMarker = new Material(Resources.Load<Shader>("BuildingPlan")) { name = "Active training hut corners" };
            resources.Add(trainingMarker);
            // Bank 0 uses object 141 for blue, 142 for red. Each face carries a construction mask.
            for (int stage = 0; stage < trainingMeshes.Length; stage++)
            {
                if(IslandHud.Modern)
                {
                    trainingMeshes[stage]=Village(0,0,0,stage);
                    continue;
                }
                var mesh = ReadMesh(141, objects, faces, points, stage);
                mesh.name = $"Blue Warrior Training Hut, stage {stage}";
                trainingMeshes[stage] = mesh;
                resources.Add(mesh);
            }
        }

        internal void SetTrainingHuts(IReadOnlyList<TrainingHut> sites, TrainingHut highlighted, Vector2 focus, WorldLandscape landscape)
        {
            for (int i = 0; i < sites.Count; i++)
            {
                if (i == trainingViews.Count)
                    trainingViews.Add(new TrainingSiteView(sceneryParent, VillagePaint, sceneryResources));
                var site = sites[i];
                var view = trainingViews[i];
                if (view.SetSite(site, site.Stage < 0 ? (IslandHud.Modern?Village(0,0,0,-1):null) : trainingMeshes[site.Stage],
                    trainingMarker) ||
                    site.Stage < 0)
                {
                    view.Place(focus, landscape);
                    colliderPositionsChanged = true;
                }
                view.ShowFootprint(site.Stage >= 0 && site == highlighted);
            }
            for (int i = sites.Count; i < trainingViews.Count; i++)
                if (trainingViews[i].SetSite(null, null, null)) colliderPositionsChanged = true;
        }

        void PlaceTrainingHuts(Vector2 focus, WorldLandscape landscape)
        {
            foreach (var view in trainingViews)
                if (view.Site != null) view.Place(focus, landscape);
            foreach (var view in villageSites) if (view.Site != null) view.Place(focus, landscape);
        }

        readonly Dictionary<DwellingSite,int> doorImpacts=new();

        private void TrackDoor(SimUnit person)
        {
            if(!DoorwayClash.Ejected(person,out var house))return;
            if(!doorImpacts.TryGetValue(house,out var hit) || hit<person.DoorwayClashTurn)
                doorImpacts[house]=person.DoorwayClashTurn;
        }

        internal void SetVillageSites(IslandSimulation sim, Vector2 focus, WorldLandscape landscape,float time)
        {
            var sites=sim.Dwellings;
            doorImpacts.Clear();
            if(IslandHud.Modern)
            {
                TrackDoor(sim.MyShaman);
                for(int j=0;j<sim.MyPeopleCount;j++)
                    if(sim.MyPeople[j].DoorwayClashTurn>=0)TrackDoor(sim.MyPeople[j]);
                for(int j=0;j<sim.OtherPeople.Count;j++)
                    if(sim.OtherPeople[j].DoorwayClashTurn>=0)TrackDoor(sim.OtherPeople[j]);
            }
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                if (i == villageSites.Count)
                    villageSites.Add(new TrainingSiteView(sceneryParent, VillagePaint, sceneryResources,
                        $"{site.Tribe} {site.Name}"));
                var view = villageSites[i];
                Mesh mesh = null;
                int stage = site.Stage;
                int id = VillageObject(site.Model,site.Tribe,site.HouseVariant);
                var key = (id,stage);
                if(IslandHud.Modern) mesh=Village(landscape.DisplayModel(site),(int)site.Tribe,site.HouseVariant,stage);
                else if (stage >= 0 && !villageMeshes.TryGetValue(key, out mesh))
                {
                    mesh = ReadMesh(id, objectBank, faceBank, pointBank, stage);
                    mesh.name = $"Village building {id}, stage {stage}";
                    villageMeshes.Add(key, mesh);
                    sceneryResources.Add(mesh);
                }
                view.Walls = site.AssaultTarget;
                if (view.SetSite(site.Construction, mesh, null, stage) || stage < 0)
                {
                    view.SetBuildingSurface(site.IsGuardPost,VillagePaint,brazierMaterial);
                    view.Place(focus, landscape);
                    colliderPositionsChanged = true;
                }
                float impact=doorImpacts.Count!=0 && doorImpacts.TryGetValue(site,out var hit) ? time-hit : -1;
                if (view.Rock(site.AssaultTarget,time,impact)) colliderPositionsChanged = true;
                view.Renew(site,time,Banner((int)site.Tribe));
                view.ShowFootprint(false);
            }
            for (int i = sites.Count; i < villageSites.Count; i++)
                if (villageSites[i].SetSite(null, null, null)) colliderPositionsChanged = true;
        }

        internal TrainingHut PickVillageSite(Ray ray,float distance,out bool onStructure)
        {
            if (colliderPositionsChanged) { Physics.SyncTransforms(); colliderPositionsChanged = false; }
            TrainingHut nearest = null;
            onStructure=false;
            foreach (var view in villageSites)
            {
                if (view.Site == null || !view.Raycast(ray,distance,out var hit)) continue;
                distance = hit.distance;
                nearest = view.Site;
                onStructure=view.Structure!=null && hit.collider.transform==view.Structure.transform;
            }
            return nearest;
        }

        internal Transform VillageFrame(int index,TrainingHut hut)
        {
            // SetVillageSites follows the dwelling list in order. A change
            // of map or an unpainted foundation has no live attachment yet.
            if((uint)index>=villageSites.Count)return null;
            var view=villageSites[index];
            return view.Site==hut && view.Structure.sharedMesh?view.Structure.transform:null;
        }

        internal bool TryVillageRoof(TrainingHut hut,out Vector3 point)
        {
            foreach (var view in villageSites)
                if (view.Site==hut) { point=view.QueryAnchor; return true; }
            point=default;
            return false;
        }

        internal Mesh DiscoveryHut => trainingMeshes[4];
        internal Material DiscoverySurface => VillagePaint;

        internal bool TryPickTrainingHut(Ray ray, out Vector2Int cell, out float distance)
        {
            if (colliderPositionsChanged)
            {
                Physics.SyncTransforms();
                colliderPositionsChanged = false;
            }
            distance = 150f;
            cell = default;
            bool found = false;
            foreach (var view in trainingViews)
            {
                var site = view.Site;
                if (site == null || !view.Raycast(ray, distance, out var hit)) continue;
                distance = hit.distance;
                cell = new Vector2Int(site.X, site.Z);
                found = true;
            }
            return found;
        }

        sealed class TrainingSiteView
        {
            internal DakiniBuilding Walls;
            internal TrainingHut Site { get; private set; }
            readonly Transform root, building;
            readonly MeshFilter buildingFilter;
            internal MeshFilter Structure => buildingFilter;
            readonly MeshCollider solid;
            internal MeshCollider WallSurface => solid;
            readonly MeshRenderer planRenderer;
            readonly MeshCollider ground;
            readonly Mesh footprint;
            Vector3[] vertices;
            int stage = int.MinValue;
            int roll, tilt;
            bool flameSurface;
            readonly MeshRenderer wallRenderer;
            readonly List<Object> resources;
            private Mesh stageMesh;
            private HouseRenewal renewal;

            internal Vector3 QueryAnchor
            {
                get
                {
                    Bounds bounds=stage>=0 ? buildingFilter.sharedMesh.bounds : footprint.bounds;
                    if (!IslandHud.Modern && stage>=0 && Walls?.Settlement is DwellingSite school && school.TrainingRole.HasValue)
                    {
                        // Rendered EE anchors projected onto each school's highest roof.
                        // The Spy hut rotates around its half-cell centre.
                        Vector3 offset=school.Model switch
                        {
                            6 => new Vector3(0,0,-64),
                            7 => new Vector3(480,0,0),
                            8 => new Vector3(224,0,-320),
                            _ => Vector3.zero
                        };
                        Vector3 pivot=school.Model==6 ? new Vector3(256,0,256) : Vector3.zero;
                        Vector3 local=(pivot+Quaternion.Euler(0,Site.Orientation*90f,0)*offset)/512f;
                        local.y=bounds.max.y;
                        return root.TransformPoint(local);
                    }
                    Vector3 top=new Vector3(bounds.center.x,bounds.max.y,bounds.center.z);
                    return (stage>=0 ? building : root).TransformPoint(top);
                }
            }

            internal TrainingSiteView(Transform parent, Material wallMaterial, List<Object> resources, string title = "Warrior Training Hut")
            {
                this.resources=resources;
                root = new GameObject(title).transform;
                root.SetParent(parent, false);
                building = new GameObject("Construction").transform;
                building.SetParent(root, false);
                buildingFilter = building.gameObject.AddComponent<MeshFilter>();
                wallRenderer = building.gameObject.AddComponent<MeshRenderer>();
                wallRenderer.sharedMaterial = wallMaterial;
                wallRenderer.shadowCastingMode = ShadowCastingMode.On;
                solid = building.gameObject.AddComponent<MeshCollider>();
                planRenderer = root.gameObject.AddComponent<MeshRenderer>();
                planRenderer.shadowCastingMode = ShadowCastingMode.Off;
                ground = root.gameObject.AddComponent<MeshCollider>();
                footprint = new Mesh { name = "Building footprint" };
                root.gameObject.AddComponent<MeshFilter>().sharedMesh = footprint;
                resources.Add(footprint);
            }

            private void SetFootprint(TrainingHut site)
            {
                var corners=new Dictionary<Vector2Int,int>();
                var points=new List<Vector3>();
                var uv=new List<Vector2>();
                var indices=new List<int>();
                int Corner(int x,int z)
                {
                    var key=new Vector2Int(x,z);
                    if (corners.TryGetValue(key,out int index)) return index;
                    index=points.Count;
                    corners.Add(key,index);
                    points.Add(new Vector3(x-.5f,0,z-.5f));
                    uv.Add(new Vector2((x+1)/3f,(z+1)/3f));
                    return index;
                }
                // The invisible picking surface and the occupied map cells must
                // coincide, including the half-cell origin of the Spy school.
                BuildingPlots.VisitFootprint(site.PlanModel,site.Orientation,(x,z)=>
                {
                    int a=Corner(x,z),b=Corner(x,z+1),c=Corner(x+1,z+1),d=Corner(x+1,z);
                    indices.Add(a); indices.Add(b); indices.Add(c);
                    indices.Add(a); indices.Add(c); indices.Add(d);
                });
                vertices=points.ToArray();
                footprint.Clear();
                footprint.vertices=vertices;
                footprint.SetUVs(0,uv);
                footprint.SetTriangles(indices,0);
                ground.sharedMesh=footprint;
            }

            internal void ShowFootprint(bool visible)
            {
                if (planRenderer.enabled != visible) planRenderer.enabled = visible;
            }

            internal bool SetSite(TrainingHut site, Mesh mesh, Material marker, int? displayedStage = null)
            {
                if (site == Site && (site == null || ((displayedStage ?? site.Stage) == stage &&
                    (stage < 0 || stageMesh == mesh)))) return false;
                if(site!=Site)EndRenewal();
                if (site!=null && (Site==null || site.PlanModel!=Site.PlanModel || site.Orientation!=Site.Orientation))
                    SetFootprint(site);
                Site = site;
                root.gameObject.SetActive(site != null);
                if (site == null) return true;
                stage = displayedStage ?? site.Stage;
                roll = tilt = 0;
                planRenderer.sharedMaterial = marker;
                building.gameObject.SetActive(mesh!=null);
                if (mesh!=null)
                {
                    stageMesh=mesh;
                    buildingFilter.sharedMesh = mesh;
                    solid.sharedMesh = stage>=0 ? mesh : null;
                    // A native orientation-0 building's centre is 76 world units west
                    // and 20 south of the placed marker. The western run reversed both.
                    var facing = Quaternion.Euler(0f, site.Orientation * 90f, 0f);
                    building.localRotation = facing;
                    building.localPosition = HousePivot(site.PlanModel,site.Orientation);
                }
                return true;
            }

            private void EndRenewal()
            {
                if(renewal==null)return;
                buildingFilter.sharedMesh=stageMesh;
                resources.Remove(renewal.Skin);
                Object.Destroy(renewal.Skin);
                renewal=null;
            }

            internal void Renew(DwellingSite site,float time,int clan)
            {
                if(!IslandHud.Modern || !site.Renewing(Mathf.FloorToInt(time)))
                {
                    EndRenewal();
                    return;
                }
                if(renewal!=null && (renewal.Site!=site || renewal.Began!=site.RenewalTurn))EndRenewal();
                if(renewal==null)
                {
                    int seed=VillageSeed(site.Model,(int)site.Tribe,site.HouseVariant);
                    int prior=VillageSeed(site.Model-1,(int)site.Tribe,site.HouseVariant);
                    renewal=new HouseRenewal(site,prior,seed,clan);
                    resources.Add(renewal.Skin);
                }
                renewal.Pose(time);
                if(buildingFilter.sharedMesh!=renewal.Skin)buildingFilter.sharedMesh=renewal.Skin;
            }

            internal void SetBuildingSurface(bool beacon, Material surface, Material flame)
            {
                if (beacon) building.localPosition=Vector3.zero;
                bool lit=stage>=0 && buildingFilter.sharedMesh.subMeshCount>1;
                if (lit!=flameSurface)
                {
                    wallRenderer.sharedMaterials=lit ? new[]{surface,flame} : new[]{surface};
                    flameSurface=lit;
                }
                // The original guard beacon occupies a fraction of a cell and has no plan.
                ground.enabled=!beacon;
            }

            bool jolted;

            internal bool Rock(DakiniBuilding walls,float time,float impact)
            {
                if(IslandHud.Modern)
                {
                    bool contact=impact>=0 && impact<11;
                    if(!(walls?.RockTurns>0) && roll==0 && !contact && !jolted)return false;
                    roll=walls?.RockTurns??0;
                    jolted=contact;
                    var angle=Quaternion.Euler(0,Site.Orientation*90f,0)*Rattle(walls,time);
                    building.localRotation=contact ? angle*DoorwayClash.Jolted(impact) : angle;
                    return true;
                }
                int nextRoll = walls?.Roll ?? 0, nextTilt = walls?.Tilt ?? 0;
                if (nextRoll == roll && nextTilt == tilt) return false;
                roll = nextRoll;
                tilt = nextTilt;
                const float degrees = 360f / 2048f;
                building.localRotation = Quaternion.Euler(0, Site.Orientation * 90f, 0) * Quaternion.Euler(tilt * degrees, 0, roll * degrees);
                return true;
            }

            internal void Place(Vector2 focus, WorldLandscape landscape)
            {
                float x = WorldMap.Near(Site.X, focus.x), z = WorldMap.Near(Site.Z, focus.y);
                root.position = new Vector3(x, landscape.DisplayAltitude(x,z,Walls?.Settlement?.FoundationAltitude), z);
                bool changed = false;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var point = vertices[i];
                    float y = landscape.DisplayHeight(x + point.x, z + point.z) - root.position.y + .014f;
                    if (Mathf.Abs(y - point.y) < .002f) continue;
                    vertices[i].y = y;
                    changed = true;
                }
                if (!changed) return;
                footprint.vertices = vertices;
                footprint.RecalculateBounds();
                ground.sharedMesh = footprint;
            }

            internal bool Raycast(Ray ray, float distance, out RaycastHit hit,bool includeGround=true)
            {
                hit=default;
                if (stage >= 0 && solid.Raycast(ray, out hit, distance) && !Sightline.Occludes(hit)) return true;
                return includeGround && ground.Raycast(ray, out hit, distance);
            }
        }
    }
}
