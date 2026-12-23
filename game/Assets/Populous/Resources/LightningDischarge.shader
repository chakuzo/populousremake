Shader "Populous/Lightning Discharge"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                half transverse : TEXCOORD0;
                half brightness : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.transverse = uv.y * 2.0h - 1.0h;
                o.brightness = color.a;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // The hardware lightning texture peaks at 225/255. Its blue channel
                // stays lit further into the fringe than the red and green channels.
                half level = (225.0h / 255.0h) * saturate(1.0h - abs(i.transverse));
                half alpha = level * level * i.brightness;
                half3 tint = half3(level, level, (192.0h / 255.0h) + level * .25h);
                #ifndef UNITY_COLORSPACE_GAMMA
                tint = SRGBToLinear(tint);
                #endif
                return half4(tint * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
