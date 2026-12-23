Shader "Populous/Tribal ground shadow"
{
    Properties { _Density ("Density", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-2" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Density;
            CBUFFER_END
            struct Pixel { float4 position : SV_POSITION; half4 colour : COLOR; };
            Pixel Vert(float3 position : POSITION, half4 colour : COLOR)
            {
                Pixel p;
                p.position = TransformObjectToHClip(position);
                p.colour = colour;
                #ifndef UNITY_COLORSPACE_GAMMA
                    p.colour.rgb = SRGBToLinear(p.colour.rgb);
                #endif
                return p;
            }
            half4 Frag(Pixel p) : SV_Target { return half4(p.colour.rgb,p.colour.a*_Density); }
            ENDHLSL
        }
    }
}
