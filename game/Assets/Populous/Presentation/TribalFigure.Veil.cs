using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private static readonly int Battle = Shader.PropertyToID("_Battle");
        private Vector4 lightState;

        private bool traced;
        private void Dye(int tribe)
        {
            var ink=tribe switch
            {
                1=>new Vector4(1.12f,.192f,.067f,1),
                2=>new Vector4(1.16f,.735f,.038f,1),
                4=>new Vector4(.76f,.22f,1.12f,1),
                5=>new Vector4(1.27f,.44f,.03f,1),
                6=>new Vector4(.034f,.94f,.87f,1),
                7=>new Vector4(1.23f,1.15f,.97f,1),
                _=>new Vector4(.111f,.891f,.398f,1)
            };
            fireProperties??=new MaterialPropertyBlock();
            fireProperties.SetVector("_Dye",ink);
            skin.SetPropertyBlock(fireProperties);
        }
        internal void Trace(bool show)
        {
            if(show==traced)return;
            traced=show;
            if(lightState.y+lightState.z<=0)ApplyMaterials(false);
        }

        private void ApplyMaterials(bool veil)
        {
            if (veil)
            {
                skin.sharedMaterials=new[]{assets.Veil};
                return;
            }
            if (traced)
            {
                if(!assets.Silhouette)assets.Silhouette=new Material(Resources.Load<Shader>("ThroughCanopy"));
                skin.sharedMaterials=assets.Marked??=new[]{assets.Paint,assets.Silhouette};
            }
            else skin.sharedMaterials=assets.Plain??=new[]{assets.Paint};
        }

        internal void BattleLight(float hit,bool cloak,bool soul,bool fury,float fade=0)
        {
            var requested=new Vector4(hit,cloak?1:0,soul?1+fade:0,fury?1:0);
            if (lightState==requested) return;
            bool veil=cloak || soul;
            if(veil && !assets.Veil)
            {
                var material=assets.Veil=new Material(assets.Paint)
                {
                    name="Spirit of "+role, renderQueue=(int)RenderQueue.Transparent
                };
                material.SetOverrideTag("RenderType","Transparent");
                material.SetFloat("_BattleDepth",0);
                material.SetFloat("_BattleSource",(int)BlendMode.SrcAlpha);
                material.SetFloat("_BattleTarget",(int)BlendMode.OneMinusSrcAlpha);
            }
            if(veil!=(lightState.y+lightState.z>0))
            {
                ApplyMaterials(veil);
                skin.shadowCastingMode=veil ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            lightState=requested;
            fireProperties??=new MaterialPropertyBlock();
            fireProperties.SetVector(Battle,requested);
            skin.SetPropertyBlock(fireProperties);
        }
    }
}
