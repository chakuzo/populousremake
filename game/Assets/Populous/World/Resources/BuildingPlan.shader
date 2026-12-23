Shader "Populous/Building Plan"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct Input { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float2 edge = min(i.uv, 1 - i.uv);
                // Four short corner strokes on the existing three-cell footprint.
                float2 pixel = max(fwidth(i.uv), 0.0001);
                float2 across = abs(edge - 0.035) / pixel;
                float2 pastEnd = max(0.035 - edge, edge - 0.20) / pixel;
                float d = min(max(across.x, pastEnd.y), max(across.y, pastEnd.x));
                float core = 1 - smoothstep(0.4, 1.1, d);
                half3 ink = lerp(half3(.08, .18, .19), half3(.56, .90, .76), core);
                #ifndef UNITY_COLORSPACE_GAMMA
                ink = SRGBToLinear(ink);
                #endif
                return half4(ink, 1 - smoothstep(1.1, 2.1, d));
            }
            ENDHLSL
        }
    }
}
