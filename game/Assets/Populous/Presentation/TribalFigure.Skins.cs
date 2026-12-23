using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // A tribe's followers have the same bind pose and vertex colours. Only their
        // bones, ground shadows and instantaneous picking meshes move independently.
        private sealed class FigureSkin
        {
            internal Mesh Mesh, Portrait;
            internal Material Paint, Shadow, Timber, Veil, Silhouette;
            internal Material[] Marked, Plain;
            internal Texture2D Albedo;
            internal Mesh Load, Hatchet, StrikeArc, Mango, Paddle;
            internal int[] Indices;
            internal Bounds[] Bounds;
            internal bool[] Used;
            internal int Users;
        }

        private static readonly Dictionary<(UnitRole,int),FigureSkin> skins=new();
        private (UnitRole,int) skinKey;
        private FigureSkin assets;
        private MaterialPropertyBlock shadowProperties;

        private void AcquireSkin(int tribe)
        {
            // Followers share dyeable cloth. The coastal masks have individual geometry
            // and baked pigment, shared between the in-world figure and its portrait.
            bool painted=IslandHud.Modern && !shaman;
            bool wild=tribe==8;
            bool mask=casterLook==CasterLook.Coast;
            skinKey=(role,mask ? -20-tribe : painted ? (wild ? -12 : -11) : casterLook==CasterLook.Standard ? tribe : -(int)casterLook);
            if (!skins.TryGetValue(skinKey,out assets))
            {
                assets=new FigureSkin
                {
                    Shadow=new Material(Resources.Load<Shader>("TribalGroundShadow")),
                    Bounds=jointBounds, Used=hasBounds
                };
                if (painted)
                {
                    string person=wild ? "Wayfarer" : role.ToString();
                    LoadModel(assets,"People/"+person,person,false);
                }
                else if (casterLook==CasterLook.Standard)
                {
                    assets.Mesh=MakeMesh(tribe);
                    assets.Paint=new Material(Resources.Load<Shader>("TribalFigure")) { name="Painted "+role };
                }
                else if (mask)
                    LoadModel(assets,"ShamanSculpt/Coast"+Masks[tribe],"Coastal shaman "+Masks[tribe],true);
                else LoadModel(assets,"ShamanSculpt/"+casterLook,"Masked shaman "+casterLook,true);
                assets.Indices=triangles;
                skins.Add(skinKey,assets);
            }
            else
            {
                triangles=assets.Indices;
                System.Array.Copy(assets.Bounds,jointBounds,jointBounds.Length);
                System.Array.Copy(assets.Used,hasBounds,hasBounds.Length);
            }
            assets.Users++;
        }

        private void ReleaseSkin()
        {
            if (assets==null || --assets.Users!=0) return;
            skins.Remove(skinKey);
            Destroy(assets.Mesh);
            if(assets.Portrait)Destroy(assets.Portrait);
            if (assets.Veil) Destroy(assets.Veil);
            if (assets.Silhouette) Destroy(assets.Silhouette);
            Destroy(assets.Paint);
            if (assets.Albedo) Destroy(assets.Albedo);
            Destroy(assets.Shadow);
            if (assets.Load) Destroy(assets.Load);
            if (assets.Hatchet) Destroy(assets.Hatchet);
            if (assets.Paddle) Destroy(assets.Paddle);
            if (assets.Mango) Destroy(assets.Mango);
            if (assets.StrikeArc) Destroy(assets.StrikeArc);
            if (assets.Timber) Destroy(assets.Timber);
        }
    }
}
