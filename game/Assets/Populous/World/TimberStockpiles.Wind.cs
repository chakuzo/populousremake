using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TimberStockpiles
    {
        private readonly List<SpriteRenderer> airbornePiles = new();
        private readonly List<SpriteRenderer> branches = new();
        private readonly List<SpriteRenderer> groundedPiles = new();
        private int visibleBranches, visibleAirborne, visibleGrounded;
        private CharacterArt art;
        private Camera worldCamera;

        private readonly List<MeshFilter> debris=new();
        private int liveDebris;
        private Mesh twigShape;
        private Material Roundwood=>material??=new Material(Resources.Load<Shader>("Timber")) { name="Settlement roundwood" };

        private void Tumble(int index,WindFlight flight,float fraction,bool branch)
        {
            if(index==debris.Count)
            {
                var item=new GameObject("Windblown wood");
                item.transform.SetParent(transform,false);
                item.AddComponent<MeshRenderer>().sharedMaterial=Roundwood;
                debris.Add(item.AddComponent<MeshFilter>());
            }
            var filter=debris[index];
            Mesh shape=branch ? twigShape??=new TimberGeometry().Branch() :
                meshes[0,0]??=new TimberGeometry().Build(1,false);
            if(filter.sharedMesh!=shape)
            {
                filter.sharedMesh=shape;
                filter.transform.localScale=branch?Vector3.one:BundleScale;
            }
            if(!filter.gameObject.activeSelf)filter.gameObject.SetActive(true);
            float t=flight.Age+fraction;
            var p=WindPosition(flight,fraction);
            if (flight is WindBranch limb)
            {
                filter.transform.localScale=Vector3.one*(.57f+.13f*limb.OriginHeight);
                p.y+=limb.OriginHeight*Mathf.Clamp01(1-t*.148f);
            }
            filter.transform.SetPositionAndRotation(p,
                Quaternion.Euler(t*(branch?31:18),t*13,t*(branch?16:9)));
        }

        private Vector3 WindPosition(WindFlight flight, float fraction)
        {
            float x = flight.PreviousX + GridRoutes.Delta(flight.PreviousX, flight.X, WorldMap.Width) * fraction;
            float z = flight.PreviousZ + GridRoutes.Delta(flight.PreviousZ, flight.Z, WorldMap.Width) * fraction;
            float height = Mathf.Lerp(flight.PreviousAltitude, flight.Altitude, fraction);
            return landscape.AirborneTimberPoint(x, z, height);
        }

        private void ShowSprite(List<SpriteRenderer> pool, int index, string name, Sprite sprite, Vector3 point)
        {
            if (index == pool.Count)
            {
                var item = new GameObject(name);
                item.transform.SetParent(transform, false);
                pool.Add(item.AddComponent<SpriteRenderer>());
            }
            var renderer = pool[index];
            renderer.enabled = true;
            renderer.sprite = sprite;
            renderer.transform.SetPositionAndRotation(point, worldCamera.transform.rotation);
        }

        private static void HideUnused(List<SpriteRenderer> pool, int count, ref int visible)
        {
            for (int i = count; i < visible; i++) pool[i].enabled = false;
            visible = count;
        }

        private void PresentBranches(IReadOnlyList<WindBranch> flights, float fraction)
        {
            const float framesPerTurn = 30f / IslandSimulation.TicksPerSecond;
            int count = art != null && worldCamera != null ? flights.Count : 0;
            for (int i = 0; i < count; i++)
            {
                var branch = flights[i];
                // A held original branch advanced 54 frames in 1.81 seconds.
                int frame = Mathf.FloorToInt((branch.Age + fraction) * framesPerTurn) % art.WindBranchFrames.Length;
                ShowSprite(branches, i, "Tumbling branch", art.WindBranchFrames[frame], WindPosition(branch, fraction));
            }
            HideUnused(branches, count, ref visibleBranches);
        }

        private void ShowGroundedTimber(int index, Vector2Int cell)
        {
            float x = WorldMap.Near(cell.x, landscape.Focus.x);
            float z = WorldMap.Near(cell.y, landscape.Focus.y);
            var ground = new Vector3(x, landscape.DisplayHeight(x, z) + .012f, z);
            ShowSprite(groundedPiles, index, "Dropped timber", art.LooseTimber, ground);
        }

        private WoodSource PickGroundedTimber(Ray ray, ref float distance)
        {
            WoodSource result = null;
            for (int i = 0; i < visibleGrounded; i++)
            {
                var item = groundedPiles[i].transform;
                var plane = new Plane(item.forward, item.position);
                if (!plane.Raycast(ray, out float depth) || depth >= distance) continue;
                Vector3 local = item.InverseTransformPoint(ray.GetPoint(depth));
                if (!art.HitsLooseTimber(local.x, local.y)) continue;
                foreach (var source in loose)
                {
                    if (source.Flight != null || source.Wood < WoodPerLoad ||
                        source.X != GridRoutes.Nearest(item.position.x, WorldMap.Width) ||
                        source.Z != GridRoutes.Nearest(item.position.z, WorldMap.Width)) continue;
                    distance = depth;
                    result = source;
                    break;
                }
            }
            return result;
        }
    }

    public sealed partial class WorldLandscape
    {
        internal Vector3 AirborneTimberPoint(float x, float z, float altitude)
        {
            x = WorldMap.Near(x, Focus.x);
            z = WorldMap.Near(z, Focus.y);
            return new Vector3(x, DisplayHeight(x, z) - map.SurfaceHeight(x, z) + altitude * WorldMap.HeightScale, z);
        }
    }
}
