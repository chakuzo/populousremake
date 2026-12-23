Shader "Suncrest/Selected through foreground"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            // Only a foreground prop writes bit one. Consume it once per pixel,
            // so the headpiece and folded garments do not accumulate opacity.
            Stencil { Ref 2 ReadMask 2 WriteMask 2 Comp Equal Pass Zero }
            Cull Off ZWrite Off ZTest Greater
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            half4 _Dye;
            struct V { float4 clip:SV_Position; half edge:TEXCOORD0; };
            V Vertex(float3 coord:POSITION,float3 normal:NORMAL)
            {
                V o;
                float3 world=TransformObjectToWorld(coord);
                o.clip=TransformWorldToHClip(world);
                float3 eye=GetWorldSpaceNormalizeViewDir(world);
                o.edge=1-abs(dot(eye,TransformObjectToWorldNormal(normal)));
                return o;
            }
            half4 Fragment(V i):SV_Target
            {
                half edge=smoothstep(.1h,.81h,i.edge);
                half3 cloth=lerp(half3(.25h,.68h,1),_Dye.rgb,_Dye.a);
                half3 c=lerp(cloth,half3(1,.936h,.73h),edge);
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=SRGBToLinear(c);
                #endif
                return half4(c,.32h+.41h*edge);
            }
            ENDHLSL
        }
    }
}
