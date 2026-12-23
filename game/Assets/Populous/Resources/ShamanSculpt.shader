Shader "Populous/Shaman sculpt"
{
    Properties
    {
        [HideInInspector] _Battle ("Enchantment", Vector) = (0,0,0,0)
        [HideInInspector] _BattleDepth ("Depth", Float) = 1
        [HideInInspector] _BattleSource ("Source", Float) = 1
        [HideInInspector] _BattleTarget ("Target", Float) = 0
        _BaseMap ("Character paint", 2D) = "white" {}
        [HideInInspector] _Dye ("Fabric dye", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Stencil { Ref 0 WriteMask 2 Comp Always Pass Replace }
            Blend [_BattleSource] [_BattleTarget]
            ZWrite [_BattleDepth]
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "BattleLight.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Vertex { float4 position:POSITION; half3 normal:NORMAL; half4 paint:COLOR; float2 uv:TEXCOORD0; };
            struct Pixel { float4 position:SV_POSITION; half4 paint:COLOR; float2 uv:TEXCOORD0;
                           half3 normal:TEXCOORD1; float3 world:TEXCOORD2; };
            Pixel Vert(Vertex v)
            {
                Pixel p;
                p.position=TransformObjectToHClip(v.position.xyz);
                p.world=TransformObjectToWorld(v.position.xyz);
                p.normal=TransformObjectToWorldNormal(v.normal);
                p.paint=v.paint;
                p.uv=v.uv;
                return p;
            }
            half4 Frag(Pixel p) : SV_Target
            {
                half3 ink=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    ink=LinearToSRGB(ink);
                #endif
                ink=lerp(ink,p.paint.rgb,p.paint.a);
                ink=Dyed(ink);
                half3 n=normalize(p.normal);
                half3 eye=GetWorldSpaceNormalizeViewDir(p.world);
                n=dot(eye,n)<0 ? -n : n;
                half rim;
                half3 lit=StudioLight(ink,n,eye,p.world,p.position,ClothAndMetal(p.uv,p.paint.a),rim);
                return BattleLight(lit,rim,p.world);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex StudyVertex
            #pragma fragment StudyDepth
            #include "../Trial/TrialDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex StudyVertex
            #pragma fragment StudyDepth
            #include "../Trial/TrialDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex DepthOnly
            #pragma fragment Empty
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 DepthOnly(float4 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world=ApplyShadowBias(TransformObjectToWorld(position.xyz),
                    TransformObjectToWorldNormal(normal),_LightDirection);
                return ApplyShadowClamping(TransformWorldToHClip(world));
            }
            half4 Empty() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
