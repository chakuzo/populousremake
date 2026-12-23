Shader "Populous/Blast impact"
{
    Properties { [PerRendererData] _MainTex ("Explosion", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            // The native ground effect draws a complete frame once its map cell is visible.
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Pixel Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Pixel p;
                p.position = TransformObjectToHClip(position);
                p.uv = uv;
                return p;
            }
            half4 Frag(Pixel p) : SV_Target
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.uv);
            }
            ENDHLSL
        }
    }
}
