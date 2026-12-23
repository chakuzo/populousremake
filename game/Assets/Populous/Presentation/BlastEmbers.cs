using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class BlastEmbers
    {
        private readonly IslandSession game;
        private readonly Transform parent;
        private readonly List<(SimUnit unit, int until, Vector3 previous)> scorched = new();
        private readonly List<(SpriteRenderer flame, SpriteRenderer dust, Vector3 position, Vector3 step, int turn)> puffs = new();
        private readonly Stack<(SpriteRenderer flame, SpriteRenderer dust)> spare = new();
        private int lastTurn = -1;

        internal BlastEmbers(IslandSession game, Transform parent)
        {
            this.game = game;
            this.parent = parent;
        }

        internal void OnScorched(SimUnit unit)
        {
            // A direct hostile hit set the original OnFireCount to 16..31.
            // Vary the presentation without consuming the combat random stream.
            int turn = game.Sim.TickNumber;
            int variation = (turn ^ Mathf.RoundToInt(unit.X * 512) ^ Mathf.RoundToInt(unit.Z * 512)) & 15;
            int index = scorched.FindIndex(s => s.unit == unit);
            var entry = (unit, turn + 16 + variation, EmissionPoint(unit));
            if (index < 0) scorched.Add(entry);
            else scorched[index] = entry;
        }

        private Vector3 EmissionPoint(SimUnit unit)
        {
            float height = TerrainSurface.SpellAltitude(game.Map,unit.X,unit.Z) + unit.AirHeight + 16;
            return new Vector3(unit.X,height,unit.Z);
        }

        private SpriteRenderer NewSprite(string label)
        {
            var sprite = new GameObject(label).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(parent, false);
            return sprite;
        }

        internal void Present()
        {
            if (scorched.Count == 0 && puffs.Count == 0) return;
            int turn = game.Sim.TickNumber;
            if (turn != lastTurn)
            {
                lastTurn = turn;
                for (int i = scorched.Count - 1; i >= 0; i--)
                {
                    var (unit, until, start) = scorched[i];
                    if (turn >= until || !unit.IsAlive || unit.IsDrowning || unit.IsInsideHut)
                    {
                        scorched.RemoveAt(i);
                        continue;
                    }
                    SpriteRenderer flame, dust;
                    if (spare.Count > 0) (flame, dust) = spare.Pop();
                    else
                    {
                        flame = NewSprite("Blast ember");
                        flame.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                        dust = NewSprite("Blast smoke");
                        dust.transform.SetParent(flame.transform, false);
                        dust.sortingOrder = 1;
                    }
                    Vector3 end = EmissionPoint(unit);
                    if (game.Sim.TryBlastFlightPose(unit,0,out var flight))
                        start = new Vector3(flight.x,flight.altitude+16,flight.z);
                    var increment = new Vector3(GridRoutes.Delta(start.x,end.x,game.Map.Size),end.y-start.y,
                        GridRoutes.Delta(start.z,end.z,game.Map.Size));
                    scorched[i] = (unit,until,end);
                    flame.enabled = dust.enabled = true;
                    puffs.Add((flame,dust,end,increment,turn));
                }
            }

            var rotation = game.Rig.Camera.transform.rotation;
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                int age = turn - p.turn;
                if (age >= 7)
                {
                    p.flame.enabled = p.dust.enabled = false;
                    spare.Push((p.flame, p.dust));
                    puffs.RemoveAt(i);
                    continue;
                }
                // The person's puff stays at the position where it was released.
                // Both tables change banks on the fourth turn. Ordinary effect 3
                // uses tiles 314 and 318, and effect 10 starts at 1120 then 1124.
                int frame = Mathf.FloorToInt((age + game.RenderTurnFraction) * (30f / IslandSimulation.TicksPerSecond)) & 3;
                p.flame.sprite = age < 4 ? game.Art.FirewarriorFire[frame] : game.Art.BlastFire[1 + frame];
                p.dust.sprite = game.Art.BuildingDust[(age < 4 ? 0 : 4) + frame];
                // The ember and smoke copy InterpolatePosInc at birth and retain it
                // for their whole lifetime even though their stored D3 positions stay fixed.
                Vector3 raw = p.position - p.step * (1 - game.RenderTurnFraction);
                var point = game.WorldPoint(raw.x,raw.z);
                point.y += raw.y * WorldMap.HeightScale - game.Map.SurfaceHeight(raw.x,raw.z);
                point += rotation * (Vector3.up * p.flame.sprite.bounds.extents.y);
                p.flame.transform.SetPositionAndRotation(point,rotation);
            }
        }
    }
}
