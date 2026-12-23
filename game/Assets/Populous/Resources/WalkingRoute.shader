Shader "Populous/Walking Route"
{
    Properties { [HideInInspector] _Planning ("Route preview", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Planning;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float3 mark : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float3 mark : TEXCOORD0)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position);
                output.mark = mark;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Reflect the two rounded strokes of a chevron about its travel direction.
                float2 p = float2(abs(input.mark.x), input.mark.y - .12);
                float2 arm = float2(.155, -.22);
                float along = saturate(dot(p, arm) / dot(arm, arm));
                float edge = length(p - along * arm) - .039;
                // Open blue diamonds distinguish a possible path from issued movement chevrons.
                if (_Planning > .5)
                    edge = abs(abs(input.mark.x) + abs(input.mark.y) - .185) * .7071 - .032;
                float pixel = max(fwidth(edge), .001);
                half core = 1 - smoothstep(-.5 * pixel, .5 * pixel, edge);
                float rim = max(.024, .7 * pixel);
                half opacity = 1 - smoothstep(rim - .5 * pixel, rim + .5 * pixel, edge);
                half3 colour = lerp(half3(.07, .22, .20), half3(.73, .98, .84), core);
                if (_Planning > .5) colour = lerp(half3(.06, .16, .24), half3(.54, .85, 1), core);
                #ifndef UNITY_COLORSPACE_GAMMA
                colour = SRGBToLinear(colour);
                #endif
                return half4(colour, opacity * input.mark.z);
            }
            ENDHLSL
        }
    }
}
