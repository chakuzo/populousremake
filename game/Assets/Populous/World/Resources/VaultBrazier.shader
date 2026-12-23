Shader "Populous/Vault Brazier"
{
    Properties
    {
        _Flames ("Original flames", 2DArray) = "" {}
        _FlameFrame ("Turn", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D_ARRAY(_Flames);
            SAMPLER(sampler_Flames);
            float _FlameFrame;
            struct Vertex { float4 position : POSITION; float4 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output Vert(Vertex v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv.xy;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                return SAMPLE_TEXTURE2D_ARRAY(_Flames, sampler_Flames, i.uv, _FlameFrame);
            }
            ENDHLSL
        }
    }
}
