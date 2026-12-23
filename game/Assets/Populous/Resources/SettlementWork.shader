Shader "Populous/Settlement Work"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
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

            struct Varyings { float4 position : SV_POSITION; float3 mark : TEXCOORD0; half4 tint : COLOR; };
            Varyings Vert(float3 position : POSITION, float3 mark : TEXCOORD0, half4 colour : COLOR)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position);
                output.mark = mark;
                output.tint = colour;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.mark.xy;
                half4 tint = input.tint;
                if (input.mark.z > .5)
                {
                    // Two overlapping lobes give the expanding earth puff a soft, irregular edge.
                    float2 lobe = (p - float2(.38, .20)) * float2(1.6, 1.8);
                    float density = max(saturate(1 - dot(p, p)), .74 * saturate(1 - dot(lobe, lobe)));
                    tint.a *= density * density;
                }
                else
                {
                    float edge = abs(p.y + .18 * p.x) + .78 * abs(p.x) - .80;
                    float aa = max(.5 * fwidth(edge), .01);
                    tint.a *= 1 - smoothstep(-aa, aa, edge);
                    tint.rgb *= lerp(.52, 1.04, smoothstep(-.18, .15, p.y - .2 * p.x));
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                tint.rgb = SRGBToLinear(tint.rgb);
                #endif
                return tint;
            }
            ENDHLSL
        }
    }
}
