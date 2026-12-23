Shader "Populous/Trial accent"
{
    Properties { _Ink ("Ink", Color)=(1,1,1,1) _Flare("Light",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Ink;
                float _Flare;
            CBUFFER_END
            struct V {float4 position:SV_POSITION; float2 uv:TEXCOORD0;};
            V Vert(float4 vertex:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.position=TransformObjectToHClip(vertex.xyz);
                o.uv=2*uv-1;
                return o;
            }
            half4 Frag(V p):SV_Target
            {
                half f=saturate(1-length(p.uv));
                half a=f*f*(3-2*f);
                if (_Flare>.5)
                {
                    half spike=abs(p.uv.x*p.uv.y)*240;
                    a=max(a*.69,f*saturate(1-spike));
                    a=saturate(a+pow(f,10)*1.5);
                }
                return half4(_Ink.rgb,_Ink.a*a);
            }
            ENDHLSL
        }
    }
}
