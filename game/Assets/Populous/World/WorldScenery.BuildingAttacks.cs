using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        private sealed class DakiniView
        {
            internal MeshFilter Filter;
            internal MeshRenderer Renderer;
            internal MeshCollider Collider;
            internal readonly Mesh[] Meshes = new Mesh[5];
            internal readonly Mesh[] ModelledMeshes = new Mesh[5];
            internal readonly HutFragments[] Fragments = new HutFragments[5];
            internal DakiniBuilding Site;
            internal int ObjectId, Stage = 4, Model, Tribe;
            internal readonly HutFragments[] Collapsed = new HutFragments[5];
            internal bool UseModelledHut;
            internal Quaternion RestRotation;
            internal int Roll, Tilt;
        }

        private readonly Dictionary<Vector2Int, DakiniView> dakiniViews = new Dictionary<Vector2Int, DakiniView>();
        private readonly byte[] buildingShapes;
        private readonly Dictionary<int,(int x,int z,int scale)[]> buildingEmitters=new();

        internal (int x,int z,int scale)[] RoofEmitters(DakiniBuilding site,int model)
        {
            int id,orientation;
            if (site.Settlement!=null)
            {
                id=VillageObject(model,site.Owner,site.Settlement.HouseVariant);
                orientation=site.Settlement.Orientation;
            }
            else if (dakiniViews.TryGetValue(new Vector2Int(site.X,site.Z),out var building))
            {
                id=building.ObjectId;
                orientation=Mathf.RoundToInt(building.RestRotation.eulerAngles.y/90f)&3;
            }
            else return System.Array.Empty<(int,int,int)>();

            // Each facing selects its own SHAPES.DAT record, including an independent
            // origin. Both the fire and the rising smoke use the same six triples.
            int shape=objectBank[id*ObjectBytes+44+orientation];
            if (buildingEmitters.TryGetValue(shape,out var cached)) return cached;
            int record=shape*48;
            if (record+44>buildingShapes.Length) return System.Array.Empty<(int,int,int)>();
            int start=record+26,count=0;
            while (count<6 && buildingShapes[start+3*count+2]!=0) count++;
            var anchors=new (int x,int z,int scale)[count];
            int xOrigin=8*(buildingShapes[record+2]+1),zOrigin=8*(buildingShapes[record+3]+1);
            for (int i=0;i<count;i++)
            {
                int p=start+i*3;
                anchors[i]=(buildingShapes[p]-xOrigin,buildingShapes[p+2]-zOrigin,10*(buildingShapes[p+1]+1));
            }
            return buildingEmitters[shape]=anchors;
        }
        private List<Object> dakiniResources;
        private Material originalHutMaterial, modelledHutMaterial;
        private bool modelledHuts;

        private DakiniView AddDakiniView(Vector2Int cell, MeshFilter filter, int id, byte[] objects, byte[] faces,
            byte[] points, List<Object> resources, int model,int tribe)
        {
            var view = new DakiniView { ObjectId=id, Filter = filter, RestRotation = filter.transform.localRotation, UseModelledHut = id!=94 && !IslandHud.Modern, Model=model, Tribe=tribe };
            view.Renderer = filter.GetComponent<MeshRenderer>();
            dakiniResources = resources;
            originalHutMaterial = view.Renderer.sharedMaterial;
            view.Collider = filter.gameObject.AddComponent<MeshCollider>();
            view.Collider.sharedMesh = filter.sharedMesh;
            view.Meshes[4] = filter.sharedMesh;
            for (int stage = 0; stage < 4; stage++)
            {
                if(IslandHud.Modern)
                {
                    view.Meshes[stage]=Village(model,tribe,0,stage);
                    continue;
                }
                var mesh = ReadMesh(id, objects, faces, points, stage);
                mesh.name = $"Dakini building {id}, construction stage {stage}";
                view.Meshes[stage] = mesh;
                resources.Add(mesh);
            }
            var material = filter.GetComponent<MeshRenderer>().sharedMaterial;
            for (int stage = 0; stage <= 4; stage++)
            {
                var corners = new List<int>();
                var mesh = IslandHud.Modern ? Village(model,tribe,0,stage,corners) : ReadMesh(id, objects, faces, points, stage, fragmentCorners: corners);
                mesh.name = $"Detached building faces {id}, stage {stage}";
                resources.Add(mesh);
                view.Fragments[stage] = new HutFragments(filter.transform.parent, material, mesh, corners);
            }
            dakiniViews.Add(cell, view);
            return view;
        }

        internal void SetDakiniHutStyle(bool modelled)
        {
            if (IslandHud.Modern || modelledHuts == modelled || originalHutMaterial == null) return;
            if (modelled && modelledHutMaterial == null)
            {
                modelledHutMaterial = new Material(Resources.Load<Shader>("ModelledHut")) { name = "Village clay, timber and thatch" };
                modelledHutMaterial.SetTexture("_Atlas", originalHutMaterial.GetTexture("_Atlas"));
                dakiniResources.Add(modelledHutMaterial);
            }
            modelledHuts = modelled;
            foreach (var view in dakiniViews.Values)
            {
                if (view.Stage >= 0) ShowHutStage(view, view.Stage);
                foreach (var fragments in view.Fragments)
                    fragments.SetSurface(modelled && view.UseModelledHut ? modelledHutMaterial : null, dakiniResources);
                foreach (var pieces in view.Collapsed)
                    pieces?.SetSurface(modelled && view.UseModelledHut ? modelledHutMaterial : null,dakiniResources);
            }
        }

        private void ShowHutStage(DakiniView view, int stage)
        {
            var installed = view.Meshes[stage];
            bool modelled=modelledHuts && view.UseModelledHut;
            if (modelled && view.ModelledMeshes[stage] == null)
            {
                view.ModelledMeshes[stage] = ModelledHut.Build(installed, installed.vertices);
                dakiniResources.Add(view.ModelledMeshes[stage]);
            }
            view.Renderer.sharedMaterial = modelled ? modelledHutMaterial : originalHutMaterial;
            view.Filter.sharedMesh = modelled ? view.ModelledMeshes[stage] : installed;
            view.Collider.sharedMesh = installed;
        }

        private HutFragments CollapseFragments(DakiniView view,int stage)
        {
            if (view.Collapsed[stage]!=null) return view.Collapsed[stage];
            var polygons=new List<int>();
            var mesh=IslandHud.Modern ? Village(view.Model,view.Tribe,0,stage,polygons,true) : ReadMesh(view.ObjectId,objectBank,faceBank,pointBank,stage,fragmentCorners:polygons,allFragments:true);
            mesh.name=$"Collapsed building {view.ObjectId}, stage {stage}";
            dakiniResources.Add(mesh);
            var pieces=new HutFragments(view.Filter.transform.parent,originalHutMaterial,mesh,polygons);
            if (modelledHuts && view.UseModelledHut) pieces.SetSurface(modelledHutMaterial,dakiniResources);
            view.Collapsed[stage]=pieces;
            return pieces;
        }

        internal void SetDakiniBuildings(IReadOnlyList<DakiniBuilding> sites, int turn, float fraction,WorldLandscape landscape)
        {
            if (sites.Count == 0)
            {
                foreach (var view in dakiniViews.Values)
                {
                    if (view.Site == null) continue;
                    view.Site = null;
                    view.Stage = 4;
                    view.Filter.gameObject.SetActive(true);
                    ShowHutStage(view, 4);
                    view.Filter.transform.localRotation = view.RestRotation;
                    view.Roll = view.Tilt = 0;
                    foreach (var fragments in view.Fragments) fragments.Stop();
                    foreach (var pieces in view.Collapsed) pieces?.Stop();
                    colliderPositionsChanged = true;
                }
                return;
            }
            foreach (var site in sites)
            {
                if (site.Settlement != null) continue;
                var view = dakiniViews[new Vector2Int(site.X, site.Z)];
                view.Site = site;
                int stage = site.Destroyed ? -1 : site.Stage;
                bool cage=IslandHud.Modern && site.IsPrison;
                if (cage && stage>=0)
                {
                    // The stronghold has a single structural hit pool. Ribs break
                    // off gradually without changing the actual rescue threshold.
                    float life=site.Durability/(float)Mathf.Max(1,site.MaxDurability);
                    int damageStage=life>.78f?4:life>.54f?3:life>.29f?2:life>.09f?1:0;
                    stage=Mathf.Min(damageStage,view.Stage);
                }
                if (site.FoundationAltitude.HasValue)
                {
                    var p=view.Filter.transform.position;
                    p.y=landscape.DisplayAltitude(p.x,p.z,site.FoundationAltitude);
                    view.Filter.transform.position=p;
                }
                if (cage && stage<view.Stage)
                {
                    for(int i=view.Stage;i>stage;i--)
                        view.Fragments[i].Release(turn,site.X,site.Z);
                }
                else if (stage < view.Stage && site.LastVisualLossTurn >= 0)
                {
                    var pieces=stage<0 && site.LastVisualLossTurn==site.CollapseTurn ?
                        CollapseFragments(view,site.CollapseStage) : view.Fragments[view.Stage];
                    var gust=IslandHud.Modern?site.LiftedBy(view.Stage,site.LastVisualLossTurn):null;
                    pieces.Release(site.LastVisualLossTurn,site.X,site.Z,gust);
                    if(gust!=null)
                        for(int layer=view.Stage-1;layer>stage;layer--)
                            view.Fragments[layer].Release(site.LastVisualLossTurn,site.X,site.Z,gust);
                }
                foreach (var pieces in view.Collapsed)
                    pieces?.Present(turn,fraction,view.Filter.transform.position,view.RestRotation);
                foreach (var fragments in view.Fragments)
                    fragments.Present(turn, fraction, view.Filter.transform.position, view.RestRotation);
                if (IslandHud.Modern && stage>=0 && (site.RockTurns>0 || view.Roll!=0))
                {
                    view.Roll=site.RockTurns;
                    view.Filter.transform.localRotation=view.RestRotation*Rattle(site,turn+fraction);
                    colliderPositionsChanged=true;
                }
                else if (!IslandHud.Modern && stage >= 0 && (site.Roll != view.Roll || site.Tilt != view.Tilt))
                {
                    const float degreesPerUnit = 360f / 2048;
                    view.Roll = site.Roll;
                    view.Tilt = site.Tilt;
                    view.Filter.transform.localRotation = view.RestRotation *
                        Quaternion.Euler(view.Tilt * degreesPerUnit, 0, view.Roll * degreesPerUnit);
                    colliderPositionsChanged = true;
                }
                if (stage == view.Stage) continue;
                view.Stage = stage;
                view.Filter.gameObject.SetActive(stage >= 0);
                if (stage >= 0) ShowHutStage(view, stage);
                colliderPositionsChanged = true;
            }
        }

        private static Quaternion Rattle(DakiniBuilding wall,float time)
        {
            // A low resonant flex around the foot, overlaid with the
            // quicker vibration of the impact. Decay follows actual hits.
            if(wall==null || wall.RockTurns<=0)return Quaternion.identity;
            if(wall.LastRoofBlow>=0 && time-wall.LastRoofBlow<4 && wall.RockTurns<=4)
            {
                float t=Mathf.Clamp01((time-wall.LastRoofBlow)*.25f);
                float kick=Mathf.Sin(t*8.8f)*(1-t)*(1-t);
                return Quaternion.Euler(.94f*kick,0,-1.52f*kick);
            }
            float phase=time*.941f+wall.X*.236f+wall.Z*.473f;
            float left=wall.RockTurns-(time-Mathf.Floor(time));
            float strength=Mathf.SmoothStep(0,1,Mathf.Min(left*.235f,1));
            // Multiple strikes in a row should have a distinct return stroke,
            // even while the simulation is renewing the same six-turn impulse.
            float roll=2.14f*Mathf.Sin(phase)+.86f*Mathf.Sin(phase*2.36f);
            float tilt=1.83f*Mathf.Cos(phase*.71f)+.71f*Mathf.Sin(phase*2.14f);
            return Quaternion.Euler(tilt*strength,0,roll*strength);
        }

        internal DakiniBuilding PickDakiniBuilding(Ray ray, float distance, out Vector3 roof,bool includeGround=true)
        {
            if (colliderPositionsChanged)
            {
                Physics.SyncTransforms();
                colliderPositionsChanged = false;
            }
            roof = default;
            DakiniBuilding hit = null;
            foreach (var view in villageSites)
            {
                if (view.Site == null || view.Walls == null || view.Walls.Destroyed || !view.Raycast(ray, distance, out var wall,includeGround)) continue;
                roof = wall.point;
                distance = wall.distance;
                hit = view.Walls;
            }
            foreach (var view in dakiniViews.Values)
            {
                if (view.Site == null || view.Site.Destroyed || !view.Collider.Raycast(ray, out var wall, distance) || Sightline.Occludes(wall)) continue;
                roof = wall.point;
                distance = wall.distance;
                hit = view.Site;
            }
            return hit;
        }
    }
}
