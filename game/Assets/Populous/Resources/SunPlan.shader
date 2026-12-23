Shader "Island/Building proposal"
{
    Properties
    {
        _Mask ("Colour mask",Float) = 15
        _Write ("Depth write",Float) = 0
        _Check ("Depth test",Float) = 3
        _Blocked ("Unavailable",Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+23" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite [_Write] ZTest [_Check] ColorMask [_Mask]
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PlanVertex
            #pragma fragment PlanFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Blocked;
            CBUFFER_END
            struct ToPixel
            {
                float4 vertex : SV_POSITION;
                half3 tone : COLOR;
                half2 light : TEXCOORD0;
            };
            ToPixel PlanVertex(float3 vertex:POSITION,float3 normal:NORMAL,float4 ink:COLOR)
            {
                ToPixel o;
                float3 p=TransformObjectToWorld(vertex);
                float3 n=TransformObjectToWorldNormal(normal);
                o.vertex=TransformWorldToHClip(p);
                o.tone=ink.rgb;
                o.light=half2(abs(dot(n,SafeNormalize(_WorldSpaceCameraPos-p))),saturate(.48+.52*dot(n,half3(.52,.71,.49))));
                return o;
            }
            half4 PlanFragment(ToPixel v):SV_Target
            {
                half rim=pow(1-saturate(v.light.x),2.5);
                half3 wash=lerp(half3(.83,1,.61),half3(1,.34,.27),_Blocked);
                half3 tint=lerp(v.tone,wash,.55+_Blocked*.23)*(.61+.52*v.light.y);
                tint+=rim*wash*.41;
                #ifndef UNITY_COLORSPACE_GAMMA
                tint=SRGBToLinear(tint);
                #endif
                return half4(tint,.59+rim*.27-_Blocked*.12);
            }
            ENDHLSL
        }
    }
}
