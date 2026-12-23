Shader "Populous/Swarm insect"
{
    Properties
    {
        _MainTex ("Original insect", 2D) = "white" {}
        _HasMask ("Hardware art available", Float) = 0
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _HasMask;
            struct Vertex { float4 position : POSITION; float2 corner : TEXCOORD0; half4 colour : COLOR; };
            struct Pixel { float4 position : SV_POSITION; float2 corner : TEXCOORD0; half3 colour : COLOR; };
            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.position = TransformObjectToHClip(v.position.xyz);
                // The original hardware rasterizer draws one seven-pixel triangle per insect.
                float2 offset = float2(-5 + 7 * v.corner.x, 10 - 7 * v.corner.y);
                o.position.xy += offset * (2 * _ScreenParams.y / 600.0) / _ScreenParams.xy * o.position.w;
                o.corner = v.corner;
                o.colour = v.colour.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.colour = SRGBToLinear(o.colour);
                #endif
                return o;
            }
            half4 Frag(Pixel p) : SV_Target
            {
                // The wing mask fills the upper-left seven by six texels of a 32×32 texture.
                float2 uv = float2(p.corner.x * .4375, 1 - p.corner.y * .4375);
                half alpha = _HasMask > .5 ? SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a :
                    step(max(p.corner.x, p.corner.y), 2.0 / 7.0);
                return half4(p.colour, alpha);
            }
            ENDHLSL
        }
    }
}
