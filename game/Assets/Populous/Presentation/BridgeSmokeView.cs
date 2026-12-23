using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class BridgeSmokeView : MonoBehaviour
    {
        // The vertex and its pre-edit altitude also travel to LAN guests.
        private readonly List<(int vertex, int altitude)> latest = new List<(int, int)>();
        private int latestTurn = -1;
        private int drawnTurn = -1;
        private IslandSession session;
        private IslandSimulation simulation;
        private BridgePlumeView plumes;

        private SunMagic spells;

        internal void Initialize(IslandSession owner,SunMagic effects)
        {
            session = owner;
            spells = effects;
            simulation = owner.Sim;
            simulation.BridgeSmoke += Emit;
        }

        private void Emit(float x, float z)
        {
            int ix = Mathf.RoundToInt(x - TerrainSurface.VertexOffset);
            int iz = Mathf.RoundToInt(z - TerrainSurface.VertexOffset);
            Add(simulation.TickNumber, ix + iz * session.Map.Size, session.Map.GetHeight(ix, iz));
        }

        internal IReadOnlyList<(int vertex, int altitude)> Emissions(int turn) =>
            latestTurn == turn ? latest : null;

        internal void Add(int turn, int index, int altitude)
        {
            if (turn != latestTurn)
            {
                latest.Clear();
                latestTurn = turn;
            }
            latest.Add((index, altitude));
        }

        // Sample the final height after the local simulation turn or incoming delta has finished.
        internal void RecordChanges(int turn)
        {
            if (latestTurn != turn || turn <= drawnTurn) return;
            drawnTurn = turn;
            int size = session.Map.Size;
            foreach (var sample in latest)
            {
                if (!BridgePlumeView.Emits(sample.vertex, turn)) continue;
                int height = session.Map.GetHeight(sample.vertex % size, sample.vertex / size);
                if (height == sample.altitude || Mathf.Max(height, sample.altitude) <= session.Map.WaterHeight + 1) continue;
                if (spells) spells.DisplaceSoil(turn,sample.vertex,sample.altitude,height);
                if (plumes == null) plumes = BridgePlumeView.Create(session, transform);
                plumes.Add(turn, sample.vertex, sample.altitude, height);
            }
        }

        internal void Present(float fraction) => plumes?.Present(session.Sim.TickNumber, fraction);
        internal void ClearPlumes()
        {
            plumes?.Clear();
            if(spells)spells.ClearBridgeSpray();
        }

        internal void Clear()
        {
            ClearPlumes();
            latest.Clear();
            latestTurn = drawnTurn = -1;
        }

        private void OnDestroy()
        {
            if (simulation != null) simulation.BridgeSmoke -= Emit;
        }
    }
}
