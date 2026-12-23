using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed class TrainingPlanPreview : IDisposable
    {
        private readonly GameObject display;
        private readonly Mesh mesh;
        private readonly Material material;
        // The balloon workshop has the largest foundation (17 squares).
        private const int MaxTiles=18;
        private readonly Vector3[] vertices = new Vector3[MaxTiles*4];
        private readonly Vector3[] tileUV = new Vector3[MaxTiles*4];
        private readonly Vector4[] edges = new Vector4[MaxTiles*4];
        private readonly int[] indices = new int[MaxTiles*6];
        private readonly List<Vector2Int> footprint=new(MaxTiles);
        private int previousModel=-1,previousOrientation=-1,meshTiles;
        private static readonly Vector2[] Corners = { Vector2.zero, Vector2.up, Vector2.right, Vector2.one };
        private enum Tile { Clear, Blocked, Entrance, PaleGround, RedGround, WhiteArrow }

        // Local +Z points out through the doorway. The two jambs share the front wall.
        private static readonly Vector2[] Feet =
        {
            new(-1.12f, 1.18f), new(1.12f, 1.18f), new(1.12f, -1.18f), new(-1.12f, -1.18f),
            new(-.4f, 1.18f), new(.4f, 1.18f)
        };
        private static readonly (int from, int to)[] Beams =
        {
            (0, 4), (1, 5), (2, 6), (3, 7), // Corner posts
            (4, 5), (5, 6), (6, 7), (7, 4), // Eaves
            (4, 8), (5, 8), (6, 9), (7, 9), (8, 9), // Rafters and ridge
            (10, 12), (11, 13), (12, 13) // Door posts and lintel
        };
        private readonly Mesh frameMesh;
        private readonly GameObject surveyFrame;
        private readonly Material frameMaterial;
        private readonly Vector3[] frameNodes = new Vector3[14];
        private readonly Vector3[] beamEnds = new Vector3[Beams.Length * 4];
        private readonly Vector3[] oppositeEnds = new Vector3[Beams.Length * 4];
        private bool frameBlocked;
        private readonly MeshFilter proposal,proposalDepth;
        private readonly Material proposed,depth;

        private MeshFilter AddProposal(Material skin)
        {
            var root=new GameObject(skin.name);
            root.transform.SetParent(display.transform,false);
            var filter=root.AddComponent<MeshFilter>();
            var output=root.AddComponent<MeshRenderer>();
            output.sharedMaterial=skin;
            output.shadowCastingMode=ShadowCastingMode.Off;
            output.receiveShadows=false;
            return filter;
        }

        internal TrainingPlanPreview(Transform parent)
        {
            display = new GameObject("Building footprint");
            display.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Projected building plan" };
            mesh.MarkDynamic();
            material = new Material(Resources.Load<Shader>("TrainingPlan"));
            display.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = display.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var frame = surveyFrame = new GameObject("Survey frame", typeof(MeshFilter), typeof(MeshRenderer));
            frame.transform.SetParent(display.transform, false);
            frameMesh = new Mesh { name = "Survey frame" };
            frameMesh.MarkDynamic();
            frameMesh.vertices = beamEnds;
            var sides = new Vector2[beamEnds.Length];
            var triangles = new int[Beams.Length * 6];
            for (int beam = 0; beam < Beams.Length; beam++)
            {
                int v = beam * 4, t = beam * 6;
                sides[v] = new Vector2(-1, 1);
                sides[v + 1] = new Vector2(1, 1);
                sides[v + 2] = new Vector2(-1, -1);
                sides[v + 3] = new Vector2(1, -1);
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 2; triangles[t + 4] = v + 1; triangles[t + 5] = v + 3;
            }
            frameMesh.uv2 = sides;
            frameMesh.triangles = triangles;
            frame.GetComponent<MeshFilter>().sharedMesh = frameMesh;
            frameMaterial = new Material(Resources.Load<Shader>("SurveyFrame"));
            var frameRenderer = frame.GetComponent<MeshRenderer>();
            frameRenderer.sharedMaterial = frameMaterial;
            frameRenderer.shadowCastingMode = ShadowCastingMode.Off;
            frameRenderer.receiveShadows = false;
            if(IslandHud.Modern)
            {
                // Resolve the nearest surface first. Many overlapping panels
                // of thatch must still read as a single translucent silhouette.
                material.SetFloat("_Modern",1);
                proposed=new Material(Resources.Load<Shader>("SunPlan")) {name="Building proposal",renderQueue=3023};
                depth=new Material(proposed) {name="Front of proposal",renderQueue=3022};
                depth.SetInt("_Mask",0);
                depth.SetInt("_Write",1);
                depth.SetInt("_Check",(int)CompareFunction.LessEqual);
                proposalDepth=AddProposal(depth);
                proposal=AddProposal(proposed);
            }
            display.SetActive(false);
        }

        internal void Hide()
        {
            if (display.activeSelf) display.SetActive(false);
        }

        internal void Place(IslandSession session, Vector2Int cell, int orientation, int blocked)
        {
            bool inferno=session.Sim.IsFourTribeMatch;
            int model=inferno ? session.SettlementModel : 0;
            if (model!=previousModel || orientation!=previousOrientation)
            {
                footprint.Clear();
                BuildingPlots.VisitFootprint(model,orientation,(x,z)=>footprint.Add(new Vector2Int(x,z)));
                for (int i=0;i<footprint.Count;i++)
                {
                    var at=footprint[i];
                    var border=new Vector4(footprint.Contains(at+Vector2Int.left) ? 0 : 1,
                        footprint.Contains(at+Vector2Int.right) ? 0 : 1,
                        footprint.Contains(at+Vector2Int.down) ? 0 : 1,
                        footprint.Contains(at+Vector2Int.up) ? 0 : 1);
                    for (int j=0;j<4;j++) edges[i*4+j]=border;
                }
                previousModel=model;
                previousOrientation=orientation;
            }
            int tile = 0;
            foreach (var offset in footprint)
            {
                var kind=inferno ? (blocked==0 ? Tile.PaleGround : Tile.RedGround) :
                    ((blocked & (1<<((offset.y+1)*3+offset.x+1)))==0 ? Tile.Clear : Tile.Blocked);
                WriteTile(session,cell.x+offset.x,cell.y+offset.y,tile++,kind);
            }
            var (dx,dz)=TrainingHut.PlanApproach(model,orientation);
            var facing=new Vector2Int(Math.Sign(dx),Math.Sign(dz));
            var entrance=cell+new Vector2Int(dx,dz);
            var across = new Vector2(facing.y, -facing.x);
            if (model!=17)
            {
                var arrow=inferno ? Tile.WhiteArrow : Tile.Entrance;
                WriteTile(session,entrance.x,entrance.y,tile,arrow);
                for (int j=0;j<Corners.Length;j++)
                {
                    var offset=Corners[j]-new Vector2(.5f,.5f);
                    tileUV[tile*4+j]=new Vector3(.5f+Vector2.Dot(offset,across),
                        .5f+Vector2.Dot(offset,facing),(float)arrow);
                }
                tile++;
            }
            if (meshTiles!=tile) { mesh.Clear(); meshTiles=tile; }
            mesh.SetVertices(vertices,0,tile*4);
            mesh.SetUVs(0,tileUV,0,tile*4);
            mesh.SetUVs(1,edges,0,tile*4);
            mesh.SetTriangles(indices,0,tile*6,0,false);
            // The preview moves through its vertices while its GameObject stays at the origin.
            mesh.RecalculateBounds();
            if(IslandHud.Modern)
            {
                if(surveyFrame.activeSelf)surveyFrame.SetActive(false);
                int structure=model;
                var form=session.PlanBuilding(structure);
                if(proposal.sharedMesh!=form)proposal.sharedMesh=proposalDepth.sharedMesh=form;
                proposed.SetFloat("_Blocked",blocked==0?0:1);
                var p=session.WorldPoint(cell.x,cell.y)+WorldScenery.PlanPivot(structure,orientation)+Vector3.up*.04f;
                var q=Quaternion.Euler(0,90*orientation,0);
                proposal.transform.SetPositionAndRotation(p,q);
                proposalDepth.transform.SetPositionAndRotation(p,q);
            }
            else
            {
                surveyFrame.SetActive(session.Guide);
                if (session.Guide) UpdateFrame(session, cell, facing, across, blocked != 0);
            }
            display.SetActive(true);
        }

        private void UpdateFrame(IslandSession session, Vector2Int cell, Vector2Int facing, Vector2 across, bool blocked)
        {
            if (blocked != frameBlocked)
            {
                frameMaterial.SetFloat("_Blocked", blocked ? 1f : 0f);
                frameBlocked = blocked;
            }
            float centreX = WorldMap.Near(cell.x, session.Rig.Focus.x);
            float centreZ = WorldMap.Near(cell.y, session.Rig.Focus.y);
            float highest = float.NegativeInfinity;
            bool moved = false;
            for (int i = 0; i < Feet.Length; i++)
            {
                Vector2 offset = across * Feet[i].x + (Vector2)facing * Feet[i].y;
                var ground = session.WorldPoint(cell.x + offset.x, cell.y + offset.y);
                // Keep the beams together even if the wrapped map seam falls inside the frame.
                var point = new Vector3(centreX + offset.x, ground.y + .018f, centreZ + offset.y);
                int node = i < 4 ? i : i + 6;
                moved |= !frameNodes[node].Equals(point);
                frameNodes[node] = point;
                highest = Mathf.Max(highest, point.y);
            }
            if (!moved) return;

            float eave = highest + 1.12f;
            for (int i = 0; i < 4; i++)
                frameNodes[4 + i] = new Vector3(frameNodes[i].x, eave, frameNodes[i].z);
            frameNodes[8] = (frameNodes[4] + frameNodes[5]) * .5f + Vector3.up * .72f;
            frameNodes[9] = (frameNodes[6] + frameNodes[7]) * .5f + Vector3.up * .72f;
            for (int i = 10; i <= 11; i++)
                frameNodes[i + 2] = new Vector3(frameNodes[i].x, eave - .18f, frameNodes[i].z);
            for (int i = 0; i < Beams.Length; i++)
            {
                var (from, to) = Beams[i];
                int v = i * 4;
                beamEnds[v] = beamEnds[v + 1] = frameNodes[from];
                oppositeEnds[v] = oppositeEnds[v + 1] = frameNodes[to];
                beamEnds[v + 2] = beamEnds[v + 3] = frameNodes[to];
                oppositeEnds[v + 2] = oppositeEnds[v + 3] = frameNodes[from];
            }
            frameMesh.SetVertices(beamEnds);
            frameMesh.SetUVs(0, oppositeEnds);
            var bounds = new Bounds(frameNodes[0], Vector3.zero);
            for (int i = 1; i < frameNodes.Length; i++) bounds.Encapsulate(frameNodes[i]);
            bounds.Expand(.25f);
            frameMesh.bounds = bounds;
        }

        private void WriteTile(IslandSession session, int x, int z, int tile, Tile kind)
        {
            int v = tile * 4, i = tile * 6;
            for (int j = 0; j < Corners.Length; j++)
            {
                var uv = Corners[j];
                vertices[v + j] = session.WorldPoint(x + TerrainSurface.VertexOffset + uv.x,
                    z + TerrainSurface.VertexOffset + uv.y) + Vector3.up * .018f;
                tileUV[v + j] = new Vector3(uv.x, uv.y, (float)kind);
            }

            bool cross = TerrainSurface.UsesCrossDiagonal(session.Map.GetHeight(x, z), session.Map.GetHeight(x + 1, z),
                session.Map.GetHeight(x, z + 1), session.Map.GetHeight(x + 1, z + 1));
            indices[i] = v; indices[i + 1] = v + 1; indices[i + 2] = v + (cross ? 2 : 3);
            indices[i + 3] = v + (cross ? 2 : 0); indices[i + 4] = v + (cross ? 1 : 3);
            indices[i + 5] = v + (cross ? 3 : 2);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(frameMesh);
            UnityEngine.Object.Destroy(frameMaterial);
            if(proposed)UnityEngine.Object.Destroy(proposed);
            if(depth)UnityEngine.Object.Destroy(depth);
        }
    }
}
