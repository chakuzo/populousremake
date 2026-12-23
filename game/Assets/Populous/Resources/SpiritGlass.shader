Shader "Populous/Spirit glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Figure", 2D) = "white" {}
        _SceneColour ("Scene colour available", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float _SceneColour;
            CBUFFER_END

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Pixel Vert(Vertex v)
            {
                Pixel p;
                v.position.xy *= unity_SpriteProps.xy;
                p.position=TransformObjectToHClip(v.position.xyz);
                p.uv=v.uv;
                return p;
            }
            half4 Frag(Pixel p) : SV_Target
            {
                half4 ink=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,p.uv);
                clip(ink.a-.01h);
                half3 pigment=ink.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    pigment=LinearToSRGB(pigment);
                #endif
                // The 256x256 landscape glass table weights the indexed source and
                // destination approximately 1:2 in their original palette colour space.
                half opacity=1.0h/3.0h;
                if (_SceneColour>.5)
                {
                    half3 background=SampleSceneColor(GetNormalizedScreenSpaceUV(p.position));
                    #ifndef UNITY_COLORSPACE_GAMMA
                        background=LinearToSRGB(background);
                    #endif
                    pigment=lerp(background,pigment,opacity);
                    opacity=1;
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    pigment=SRGBToLinear(pigment);
                #endif
                return half4(pigment,ink.a*opacity);
            }
            ENDHLSL
        }
    }
}
