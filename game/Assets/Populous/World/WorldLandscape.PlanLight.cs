using System;
using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        Texture2D planLight;
        readonly byte[] planLightCells = new byte[WorldMap.Width * WorldMap.Width];
        List<(TrainingHut site, int model)> visiblePlans = new(), nextPlans = new();

        void UpdatePlanLight(IslandSimulation sim)
        {
            nextPlans.Clear();
            if (sim.IsFourTribeMatch)
            {
                for (int i = 0; i < sim.Dwellings.Count; i++)
                {
                    var site = sim.Dwellings[i];
                    if (site.Tribe == sim.Viewer && site.Stage < 0 && !site.IsGuardPost)
                        nextPlans.Add((site.Construction, site.Model));
                }
            }
            else
            {
                for (int i = 0; i < sim.TrainingHuts.Count; i++)
                {
                    var site = sim.TrainingHuts[i];
                    if (site.Stage < 0) nextPlans.Add((site, 7));
                }
            }

            bool changed = nextPlans.Count != visiblePlans.Count;
            for (int i = 0; !changed && i < nextPlans.Count; i++)
                changed = nextPlans[i] != visiblePlans[i];
            if (!changed) return;
            (visiblePlans, nextPlans) = (nextPlans, visiblePlans);
            terrain.SetInteger("_HasPlans", visiblePlans.Count > 0 ? 1 : 0);
            if (visiblePlans.Count == 0) return;

            Array.Clear(planLightCells, 0, planLightCells.Length);
            foreach (var (site, model) in visiblePlans)
            {
                BuildingPlots.VisitFootprint(model, site.Orientation, (dx, dz) =>
                {
                    int x = GridRoutes.Wrap(site.X + dx, map.Size);
                    int z = GridRoutes.Wrap(site.Z + dz, map.Size);
                    planLightCells[z * map.Size + x] = 255;
                });
            }
            planLight.SetPixelData(planLightCells, 0);
            planLight.Apply(false, false);
        }
    }
}
