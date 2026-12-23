Shader "Populous/Tribal figure"
{
    Properties
    {
        [HideInInspector] _Battle ("Enchantment", Vector) = (0,0,0,0)
        [HideInInspector] _BattleDepth ("Depth", Float) = 1
        [HideInInspector] _BattleSource ("Source", Float) = 1
        [HideInInspector] _BattleTarget ("Target", Float) = 0
        [HideInInspector] _Dye ("Fabric dye", Vector) = (0,0,0,0)
        _VolleyFlash ("Firewarrior release", Range(0,1)) = 0
        _TinderLight ("Handheld fire", Vector) = (0,0,0,0)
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

            CBUFFER_START(UnityPerMaterial)
            float _VolleyFlash;
            float4 _TinderLight;
            CBUFFER_END

            struct Vertex { float4 position : POSITION; float3 normal : NORMAL; half4 tint : COLOR; float2 finish:TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; half4 tint : COLOR; half3 normal : TEXCOORD0; float3 world : TEXCOORD1; float2 finish:TEXCOORD2; };
            Pixel Vert(Vertex v)
            {
                Pixel p;
                p.position = TransformObjectToHClip(v.position.xyz);
                p.world = TransformObjectToWorld(v.position.xyz);
                p.normal = TransformObjectToWorldNormal(v.normal);
                p.tint = v.tint;
                p.finish = v.finish;
                return p;
            }
            half4 Frag(Pixel p) : SV_Target
            {
                // Match the warm key light on the island, with sky fill for faces turned away.
                half3 normal = normalize(p.normal);
                half3 eye=GetWorldSpaceNormalizeViewDir(p.world);
                normal=dot(eye,normal)<0 ? -normal : normal;
                half rim;
                half3 lit=StudioLight(Dyed(p.tint.rgb),normal,eye,p.world,p.position,ClothAndMetal(p.finish,p.tint.a),rim);
                // Palm fire uses the source palette at full brightness. The second
                // firing drawing briefly warms the figure as well as the two hands.
                half strength=saturate(dot(lit,half3(.25h,.60h,.15h))*1.45h);
                half3 flash=lerp(half3(.34h,.12h,.04h),half3(1,.68h,.13h),strength);
                // In the Spy's third drawing the tinder lights his face and bare arms.
                // Lowering his right hand moves the light down to the ground.
                half warm = saturate(1-distance(p.world,_TinderLight.xyz)*3.7h)*_TinderLight.w;
                half skin = saturate((p.tint.r-p.tint.g-.08h)*6);
                half3 colour=lerp(p.tint.rgb,lerp(lit,flash,max(_VolleyFlash,warm*skin)),p.tint.a);
                return BattleLight(colour,rim,p.world);
            }
            ENDHLSL
        }
        UsePass "Populous/Shaman sculpt/ShadowCaster"
        UsePass "Populous/Shaman sculpt/DepthOnly"
        UsePass "Populous/Shaman sculpt/DepthNormals"
    }
}
