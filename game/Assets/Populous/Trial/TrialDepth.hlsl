#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#ifdef STUDY_SCENERY
    #include "TrialSurface.hlsl"
#endif

struct DepthInput
{
    float4 position : POSITION;
    half3 normal : NORMAL;
    half4 color : COLOR;
};
struct DepthPixel
{
    float4 clip : SV_POSITION;
    half3 normal : TEXCOORD0;
    float3 world : TEXCOORD1;
};

DepthPixel StudyVertex(DepthInput v)
{
    DepthPixel o;
    o.world=TransformObjectToWorld(v.position.xyz);
    #ifdef STUDY_SCENERY
        o.world=GardenPosition(o.world,v.color.a);
    #endif
    o.clip=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(v.normal);
    return o;
}

half4 StudyDepth(DepthPixel p):SV_Target
{
    #ifdef STUDY_SCENERY
        GardenCutaway(p.world);
    #endif
    half3 n=normalize(p.normal);
    n=dot(n,_WorldSpaceCameraPos-p.world)<0 ? -n : n;
    return half4(n,0);
}
