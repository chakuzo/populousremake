#ifndef SUNLIGHT_INCLUDED
#define SUNLIGHT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"

float _SunTime;
int _HearthCount;
float4 _HearthPoint[6]; // World space centre, inverse squared reach
half4 _HearthHue[6];    // Radiance in the palette's display space

// The edge of a cloud travels across grass, trees, roofs and clothes together.
// The wave directions contain integer numbers of cycles on the wrapped island.
half3 Daylight(float3 world, float4 pixel)
{
    float2 a=world.xz*.04908738521;
    float t=_SunTime*.162;
    float q=sin(3*a.y-5*a.x+t);
    half cover=smoothstep(.26,1.31,.61*q+sin(7*a.x+4*a.y+.81*q-.66*t)
        +.31*sin(9*a.y-11*a.x+1.74*t));
    half3 sky=lerp(half3(1.02,1.012,1),half3(.873,.908,.958),cover);
    half contact=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(pixel)).indirectAmbientOcclusion;
    return sky*lerp(half3(.31,.38,.51),1,contact);
}

half3 ReflectedFire(float3 world, half3 n, half3 ink)
{
    half3 result=0;
    [loop] for (int i=0; i<_HearthCount; i++)
    {
        float3 d=_HearthPoint[i].xyz-world;
        float d2=dot(d,d);
        half falloff=saturate(1-d2*_HearthPoint[i].w);
        half facing=saturate(.54h+.46h*dot(n,d)*rsqrt(.01+d2));
        result+=_HearthHue[i].rgb*(falloff*falloff*facing);
    }
    return result*(.48h+.67h*ink);
}

#endif
