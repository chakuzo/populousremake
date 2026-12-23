Shader "Populous/Bridge Plume"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-8" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 plume : TEXCOORD1;
                half2 lightDirection : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, float4 plume : TEXCOORD1)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.plume = plume;
                o.plume.w *= smoothstep(0, .16, plume.x) * (1.0 - smoothstep(.43, 1.0, plume.x));
                o.lightDirection = mul((float3x3)UNITY_MATRIX_V, _MainLightPosition.xyz).xy;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            // Smooth value noise keeps the silhouette attached to each drifting plume.
            float VaporNoise(float2 p)
            {
                int2 cell = int2(floor(p));
                uint4 x = uint4(cell.x, cell.x + 1, cell.x, cell.x + 1);
                uint4 y = uint4(cell.y, cell.y, cell.y + 1, cell.y + 1);
                uint4 h = x * 0x9e3779b9u + y * 0x85ebca6bu;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15;
                float4 values = float4(h >> 8) * (1.0 / 16777216.0);
                float2 f = frac(p);
                f *= f * (3.0 - 2.0 * f);
                return lerp(lerp(values.x, values.y, f.x), lerp(values.z, values.w, f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float age = i.plume.x, seed = i.plume.y, damp = i.plume.z;
                float2 p = i.uv;
                float2 drift = float2(17.7 * seed + age * (.7 - seed), 43.1 * seed - .78 * age);
                float curl = VaporNoise(p * 2.15 + drift);
                float detail = VaporNoise(p * 4.3 + drift * 1.7 + curl);
                float lean = (seed - .5) * .78;
                float2 body = float2(p.x - lean * (p.y + .2), p.y + .12);
                float2 upper = (p - float2(lean * .65, .28)) * float2(1.28, 1.50);
                float mass = max(1.0 - dot(body * float2(1.12, 1.42), body * float2(1.12, 1.42)),
                                .82 - dot(upper, upper));
                float density = smoothstep(.03, .85, mass + .67 * (curl - .5) + .27 * (detail - .5));
                // Clear all four billboard edges, including the outward-leaning lobe.
                density *= 1.0 - smoothstep(.82, .995, max(abs(p.x), abs(p.y)));
                half opacity = density * i.plume.w * lerp(.61, .53, damp) * (.63 + .37 * detail);
                half light = saturate(.57 + .30 * dot(p, i.lightDirection) + .4 * (curl - .5) + .15 * p.y);
                half3 shade = lerp(half3(.42, .34, .24), half3(.40, .49, .50), damp);
                half3 sunlit = lerp(half3(.79, .69, .53), half3(.78, .83, .80), damp);
                half3 colour = lerp(shade, sunlit, light);
                #ifndef UNITY_COLORSPACE_GAMMA
                colour = SRGBToLinear(colour);
                #endif
                return half4(MixFog(colour, i.fog) * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
