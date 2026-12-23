Shader "Populous/Survey Frame"
{
    Properties { _Blocked ("Blocked", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Blocked;
            CBUFFER_END

            struct Output { float4 position : SV_POSITION; float2 stroke : TEXCOORD0; };

            Output vert(float3 endpoint : POSITION, float3 other : TEXCOORD0, float2 side : TEXCOORD1)
            {
                Output o;
                o.position = TransformObjectToHClip(endpoint);
                float4 end = TransformObjectToHClip(other);
                float2 projected = end.xy / max(end.w, .001) - o.position.xy / max(o.position.w, .001);
                float2 delta = projected * _ScaledScreenParams.xy;
                float2 perpendicular = float2(-delta.y, delta.x) * rsqrt(max(dot(delta, delta), .000001));
                // A small world-space beam with a minimum screen width survives normal play zoom.
                float radius = clamp(.011 * abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y /
                                     max(o.position.w, .001), 1.05, 3.1);
                float lateral = side.x * (radius + .8);
                o.position.xy += perpendicular * side.y * (2.0 * lateral / _ScaledScreenParams.xy) * o.position.w;
                o.stroke = float2(lateral, radius);
                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                float side = abs(i.stroke.x);
                float coverage = 1 - smoothstep(i.stroke.y - .2, i.stroke.y + .8, side);
                float core = 1 - smoothstep(i.stroke.y - .65, i.stroke.y + .1, side);
                half3 accent = lerp(half3(.659, .965, .831), half3(.863, .659, .475), _Blocked);
                half3 color = SRGBToLinear(lerp(half3(.12, .18, .18), accent, core));
                return half4(color, coverage * lerp(.86, .74, _Blocked));
            }
            ENDHLSL
        }
    }
}
