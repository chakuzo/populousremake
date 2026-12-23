#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Sunlight.hlsl"
#include "SunMaterials.hlsl"

// Components are damage, magical concealment, spirit, frenzy.
// Kept per renderer so casting on one person never recolours their whole tribe.
float4 _Battle;
half4 _Dye;
// Dye only saturated blue fabric. Leave gold, skin and pale feathers alone.
half3 Dyed(half3 ink)
{
    half mask=smoothstep(.028h,.142h,ink.b-max(ink.r,ink.g))*_Dye.a;
    half3 dye=_Dye.rgb*ink.b+min(ink.r,ink.g)*(1-_Dye.rgb)*.8h;
    return lerp(ink,dye,mask);
}

half3 StudioLight(half3 ink, half3 n, half3 eye, float3 world, float4 pixel, Garment surface, out half rim)
{
    Light key=GetMainLight(TransformWorldToShadowCoord(world));
    half sun=dot(n,key.direction);
    half shade=smoothstep(-.56h,.75h,sun);
    half lit=lerp(key.shadowAttenuation,1,GetMainLightShadowFade(world));
    // Keep the local colours readable when a roof or a fan palm hides the sun.
    half3 bounce=lerp(half3(.72,.79,.92),1,lit);
    half3 tint=lerp(half3(.663,.713,.841),half3(1.211,1.136,1.041),shade);
    ink=HandPaint(ink,surface);
    half3 c=ink*bounce*tint;
    rim=pow(1-saturate(dot(n,eye)),3)*saturate(.54h+.63h*n.y);
    c=SurfaceLight(surface,ink,c,n,eye,key.direction,lit);
    c+=half3(.123,.196,.211)*rim*(.8+.51*lit);
    c*=Daylight(world,pixel);
    return c+ReflectedFire(world,n,ink);
}

half4 BattleLight(half3 colour, half rim,float3 world)
{
    half hidden=_Battle.y;
    half soul=saturate(_Battle.z);
    half blood=_Battle.w;
    half opacity=1;
    if(blood>0)
    {
        // Keep unit and tribe colours under the travelling red edge.
        half beat=pow(.5h+.5h*sin(8.36*_SunTime-6.4*world.y),5.h);
        half band=pow(.5h+.5h*sin(23.7*world.y-8.36*_SunTime),14.h);
        half edge=rim*(.8h+.73h*beat)+.164h*band;
        half3 fury=colour*half3(1.09h,.831h,.83h)+half3(.094h,.014h,.006h)
                    +edge*half3(.82h,.187h,.031h);
        colour=lerp(colour,fury,blood);
    }
    half veil=max(soul,hidden);
    if(veil>0)
    {
        half3 spirit=lerp(half3(.28h,.79h,.89h),half3(.83h,.73h,1.h),soul);
        half glow=dot(colour,half3(.278h,.599h,.123h));
        float phase=world.y*18.72-4.48*_SunTime+.74*sin(4.5*world.x+4.2*world.z+_SunTime);
        half band=pow(.5h+.5h*sin(phase),13.h);
        half flow=.24h*band+.88h*rim;
        half3 aura=spirit*(.29h+.41h*glow+flow)+colour*.51h;
        colour=lerp(colour,aura,veil);
        opacity=lerp(opacity,.32h+.38h*rim+.14h*band,hidden);
        opacity=lerp(opacity,.56h+.37h*rim+.08h*band,soul)*saturate(2-_Battle.z);
    }
    colour=lerp(colour,half3(1.2h,.81h,.60h)+.23h*colour,_Battle.x);
    #ifndef UNITY_COLORSPACE_GAMMA
        colour=SRGBToLinear(colour);
    #endif
    return half4(colour,opacity);
}
