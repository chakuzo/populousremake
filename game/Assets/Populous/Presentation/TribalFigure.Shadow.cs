using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private const int ShadowSides = 12;
        private readonly Vector2[] footprint = new Vector2[1 + ShadowSides*2];
        private readonly Vector3[] shadowPoints = new Vector3[1 + ShadowSides*2];
        private Vector3 previousShadowAt;
        private Vector2 previousShadowSize;
        private Quaternion previousShadowHeading;
        private Mesh shadowMesh;
        private MeshRenderer shadowRenderer;
        private IslandSession island;

        private void MakeShadow()
        {
            island = GetComponentInParent<IslandSession>();
            if (island == null) island = Object.FindAnyObjectByType<IslandSession>();
            var stain = new GameObject("Contact shadow").transform;
            stain.SetParent(transform, false);
            var tris = new int[ShadowSides*9];
            var colours = new Color32[footprint.Length];
            colours[0] = new Color32(25,21,27,156);
            for (int i=0; i<ShadowSides; i++)
            {
                float a = i * Mathf.PI * 2 / ShadowSides;
                var outer = new Vector2(Mathf.Cos(a)*.302f, Mathf.Sin(a)*.231f+.012f);
                footprint[1+i] = outer * .57f;
                footprint[1+ShadowSides+i] = outer;
                colours[1+i] = new Color32(35,27,22,94);
                colours[1+ShadowSides+i] = new Color32(48,40,36,0);
                int q = i*9, next = (i+1)%ShadowSides;
                tris[q]=0; tris[q+1]=1+next; tris[q+2]=1+i;
                tris[q+3]=1+i; tris[q+4]=1+next; tris[q+5]=1+ShadowSides+next;
                tris[q+6]=1+i; tris[q+7]=1+ShadowSides+next; tris[q+8]=1+ShadowSides+i;
            }
            shadowMesh = new Mesh { name = "Follower ground contact" };
            shadowMesh.MarkDynamic();
            shadowMesh.vertices = shadowPoints; shadowMesh.colors32 = colours; shadowMesh.triangles = tris;
            stain.gameObject.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
            shadowRenderer=stain.gameObject.AddComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial=assets.Shadow;
            previousShadowAt = new Vector3(float.PositiveInfinity,0,0);
        }

        private void PlaceShadow(float width,float depth)
        {
            if (island == null) return;
            Vector3 at = transform.position;
            Quaternion heading = transform.rotation;
            if (previousShadowSize==new Vector2(width,depth) && (at-previousShadowAt).sqrMagnitude < .000001f && Mathf.Abs(Quaternion.Dot(heading,previousShadowHeading)) > .99999f) return;
            previousShadowAt = at; previousShadowHeading = heading; previousShadowSize=new Vector2(width,depth);
            float gap = Mathf.Max(0, at.y-island.WorldPoint(at.x,at.z).y);
            shadowProperties??=new MaterialPropertyBlock();
            shadowProperties.SetFloat("_Density",1f/(1f+gap*2f));
            shadowRenderer.SetPropertyBlock(shadowProperties);
            // Sample the height mesh under the whole footfall, including at the lip of a cliff.
            for (int i=0; i<footprint.Length; i++)
            {
                Vector3 foot = transform.TransformPoint(new Vector3(footprint[i].x*width,0,footprint[i].y*depth));
                Vector3 floor = island.WorldPoint(foot.x,foot.z);
                shadowPoints[i] = transform.InverseTransformPoint(floor + Vector3.up*.008f);
            }
            shadowMesh.vertices = shadowPoints;
            shadowMesh.RecalculateBounds();
        }
    }
}
