Shader "Populous/Modelled village hut"
{
    Properties { _Atlas ("Installed building trim", 2DArray) = "" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D_ARRAY(_Atlas);
        SAMPLER(sampler_Atlas);
        half4 Trim(float4 uv)
        {
            half4 ink = SAMPLE_TEXTURE2D_ARRAY(_Atlas, sampler_Atlas, uv.xy, fmod(max(uv.z,0),256.0));
            if (uv.w >= 0)
            {
                clip(ink.a-.48h);
                ink.rgb /= max(ink.a,.01h);
            }
            return ink;
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Pixel
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float4 uv : TEXCOORD2;
                half3 colour : COLOR;
                half fog : TEXCOORD3;
            };
            Pixel Vert(float3 pos : POSITION, float3 normal : NORMAL, float4 uv : TEXCOORD0, half4 colour : COLOR)
            {
                Pixel o;
                o.world = TransformObjectToWorld(pos);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.colour = colour.rgb;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Pixel i) : SV_Target
            {
                half3 pigment = i.colour;
                #ifndef UNITY_COLORSPACE_GAMMA
                    pigment = SRGBToLinear(pigment);
                #endif
                if (i.uv.z >= 0)
                {
                    half3 ink = Trim(i.uv).rgb;
                    if (i.uv.z >= 256)
                    {
                        half shade = Luminance(ink);
                        half red = smoothstep(.025h,.23h,ink.r-max(ink.g,ink.b)*1.55h);
                        half3 paint = lerp(half3(.22h,.025h,.009h),half3(.52h,.07h,.016h),shade);
                        pigment = lerp(pigment * (.70h+.40h*sqrt(saturate(shade))),paint,red);
                    }
                    else pigment = ink*1.09h;
                }
                half3 n = normalize(i.normal);
                half light = .71h+.37h*saturate(dot(n,normalize(half3(-.55h,.86h,.32h))))+.08h*n.y;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                    light *= lerp(.79h,1.h,lerp(shadow,1.h,GetMainLightShadowFade(i.world)));
                #endif
                return half4(MixFog(pigment*light,i.fog),1);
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct ShadowPixel { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; };
            ShadowPixel Vert(float3 pos : POSITION, float3 normal : NORMAL, float4 uv : TEXCOORD0)
            {
                ShadowPixel o;
                float3 world = TransformObjectToWorld(pos);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 light = normalize(_LightPosition-world);
                #else
                    float3 light = _LightDirection;
                #endif
                o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,TransformObjectToWorldNormal(normal),light)));
                o.uv = uv;
                return o;
            }
            half4 Frag(ShadowPixel p) : SV_Target
            {
                if (p.uv.z >= 0 && p.uv.w >= 0) Trim(p.uv);
                return 0;
            }
            ENDHLSL
        }
    }
}
