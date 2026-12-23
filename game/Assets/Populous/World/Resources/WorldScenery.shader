Shader "Populous/World Scenery"
{
    Properties
    {
        _Atlas ("Scenery tiles", 2DArray) = "" {}
        _SurfaceLight ("Directional light (XYZ), ambient (W)", Vector) = (-0.097333, 0.162221, 0.064889, 0.80)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D_ARRAY(_Atlas);
        SAMPLER(sampler_Atlas);
        float4 _SurfaceLight;
        struct Input
        {
            float4 pos : POSITION;
            float3 normal : NORMAL;
            float4 uv : TEXCOORD0;
        };
        half4 SceneryTexel(float4 uv)
        {
            half4 colour = SAMPLE_TEXTURE2D_ARRAY(_Atlas, sampler_Atlas, uv.xy, uv.z);
            if (uv.w >= 0)
            {
                // Keep a spatial silhouette after the colour footprint becomes very small.
                // Both passes limit only the alpha lookup to the last usable mip for this tile.
                float2 dx = ddx(uv.xy), dy = ddy(uv.xy);
                float maxGradient = exp2(3.0 - uv.w) / 32.0;
                float extent = max(dot(dx, dx), dot(dy, dy));
                half4 mask = colour;
                if (extent > maxGradient * maxGradient)
                {
                    float scale = maxGradient * rsqrt(extent);
                    mask = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Atlas, sampler_Atlas, uv.xy, uv.z, dx * scale, dy * scale);
                }
                clip(mask.a - 0.5h);
                if (colour.a < 0.0039h) colour = mask;
                colour.rgb /= colour.a;
            }
            return colour;
        }
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            struct Output
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half light : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Output Vert(Input v)
            {
                Output o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv;
                float3 normal = TransformObjectToWorldNormal(v.normal);
                o.light = _SurfaceLight.w + dot(normal, _SurfaceLight.xyz);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half4 colour = SceneryTexel(i.uv);
                return half4(MixFog(colour.rgb * i.light, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct ShadowOutput
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
            };
            ShadowOutput VertShadow(Input v)
            {
                ShadowOutput o;
                float3 world = TransformObjectToWorld(v.pos.xyz);
                float3 normal = TransformObjectToWorldNormal(v.normal);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition - world);
                #else
                float3 direction = _LightDirection;
                #endif
                o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, direction)));
                o.uv = v.uv;
                return o;
            }
            half4 FragShadow(ShadowOutput i) : SV_Target
            {
                SceneryTexel(i.uv);
                return 0;
            }
            ENDHLSL
        }
    }
}
