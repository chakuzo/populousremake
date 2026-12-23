using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class BuildingAttackEffects
    {
        private sealed class StrikeFire
        {
            internal LightningStrike Strike;
            internal Vector2Int Cell;
            internal MeshRenderer Flame;
            internal readonly SpriteRenderer[] Dust = new SpriteRenderer[7];
            internal readonly Vector2[] Offsets = new Vector2[24];
            internal readonly Vector3[] Velocities = new Vector3[24];
        }

        private readonly List<StrikeFire> strikeFires = new();

        private bool HasStrikeFire(DakiniBuilding site)
        {
            foreach (var fire in strikeFires)
                if (fire.Strike.ImpactTurn == site.LastDirectStrikeTurn &&
                    Mathf.Abs(GridRoutes.Delta(fire.Cell.x, site.X, session.Map.Size)) <= 1 &&
                    Mathf.Abs(GridRoutes.Delta(fire.Cell.y, site.Z, session.Map.Size)) <= 1) return true;
            return false;
        }

        private void UpdateStrikeFires()
        {
            if (strikeFires.Count == 0 && (session.IsNetworkGuest || session.IsNetworkHost)) return;
            foreach (var strike in simulation.RecentStrikes)
            {
                bool present = false;
                foreach (var fire in strikeFires)
                    if (fire.Strike == strike) { present = true; break; }
                if (!present) AddStrikeFire(strike);
            }
            for (int i = strikeFires.Count - 1; i >= 0; i--)
            {
                var fire = strikeFires[i];
                int age = simulation.TickNumber - fire.Strike.ImpactTurn;
                if (age < 0 || age > 30 || session.IsNetworkGuest || session.IsNetworkHost)
                {
                    Destroy(fire.Flame.gameObject);
                    foreach (var sprite in fire.Dust) Destroy(sprite.gameObject);
                    strikeFires.RemoveAt(i);
                    continue;
                }
                UpdateStrikeFire(fire, age);
            }
        }

        private void AddStrikeFire(LightningStrike strike)
        {
            var cell = new Vector2Int(Mathf.FloorToInt(strike.TargetX + .5f), Mathf.FloorToInt(strike.TargetZ + .5f));
            var fire = new StrikeFire { Strike = strike, Cell = cell, Flame = MakeFire("Lightning ground fire") };
            var random = new System.Random(unchecked(strike.ImpactTurn * 397 ^ cell.x * 127 ^ cell.y));
            for (int i = 0; i < fire.Offsets.Length; i++)
            {
                var offset = new Vector2(random.Next(-32, 32), random.Next(-32, 32));
                fire.Offsets[i] = offset / 512f;
                if (i < 2)
                {
                    // The impact pushes the first two puffs away from the hit. Later puffs rise in place.
                    var blast = Vector2.ClampMagnitude(offset * 22f, 500f);
                    fire.Velocities[i] = new Vector3(Mathf.Clamp(blast.x, -382, 382) / 512,
                        random.Next(324, 420), Mathf.Clamp(blast.y, -382, 382) / 512);
                }
                else fire.Velocities[i] = new Vector3(0, random.Next(2, 18), 0);
            }
            for (int i = 0; i < fire.Dust.Length; i++)
            {
                var obj = new GameObject("Lightning ground smoke");
                obj.transform.SetParent(transform, false);
                fire.Dust[i] = obj.AddComponent<SpriteRenderer>();
            }
            strikeFires.Add(fire);
        }

        private void UpdateStrikeFire(StrikeFire fire, int age)
        {
            var rotation = session.Rig.Camera.transform.rotation;
            Vector3 At(float x, float z, float altitude)
            {
                var point = session.WorldPoint(x, z);
                point.y += altitude * WorldMap.HeightScale - session.Map.SurfaceHeight(x, z);
                return point;
            }
            int altitude = fire.Strike.TargetAltitude;
            fire.Flame.enabled = age < 24;
            if (fire.Flame.enabled)
            {
                fire.Flame.transform.SetPositionAndRotation(At(fire.Cell.x, fire.Cell.y, altitude), rotation);
                fire.Flame.transform.localScale = Vector3.one * ((160 - 6 * age) / 512f);
                flameProperties.SetFloat(FlameFrame, age % 9);
                fire.Flame.SetPropertyBlock(flameProperties);
            }
            for (int i = 0; i < fire.Dust.Length; i++)
            {
                int birth = age - i - 1;
                var puff = fire.Dust[i];
                puff.enabled = birth >= 0 && birth < fire.Offsets.Length;
                if (!puff.enabled) continue;
                var offset = fire.Offsets[birth];
                var velocity = fire.Velocities[birth];
                float elapsed = i + session.RenderTurnFraction;
                float rise = velocity.y * elapsed;
                if (birth < 2) rise -= 32 * elapsed * Mathf.Max(0, elapsed - 1);
                var point = At(fire.Cell.x + offset.x + velocity.x * elapsed,
                    fire.Cell.y + offset.y + velocity.z * elapsed, altitude + 110 + rise);
                puff.transform.SetPositionAndRotation(point, rotation);
                int frame = (i < 4 ? 0 : 4) + (Mathf.FloorToInt(elapsed * 30 / IslandSimulation.TicksPerSecond) & 3);
                puff.sprite = session.Art.BuildingDust[frame];
            }
        }
    }
}
