Shader "Suncrest/Island daylight"
{
    Properties { _Clouds("Painted cloud belt",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            float4 _Sea;
            float _SunTime;
            struct V { float4 clip:SV_POSITION; float3 direction:TEXCOORD0; };
            V Vertex(float3 position:POSITION)
            {
                V v;
                v.clip=TransformObjectToHClip(position);
                v.direction=position;
                return v;
            }
            half4 Fragment(V v):SV_Target
            {
                float3 d=normalize(v.direction);
                float2 bearing=d.xz/max(.001,length(d.xz));
                // Solve for the tangent to the same paraboloid as the terrain.
                // This keeps cloud bases fixed to the sea as the camera orbits.
                float slope=2*_Sea.w*dot(_Sea.xy,bearing)+_Sea.z;
                float elevation=asin(clamp(d.y,-.9999,.9999))+atan(slope);
                float yaw=atan2(d.x,d.z)*.15915494+.74+_SunTime*.000181;
                float wrap=frac(yaw*2);
                float height=clamp(.107+elevation*2.49,.012,.985);
                float2 uv=float2(.02+.96*abs(2*wrap-1),height);
                half3 cloud=SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,uv,0).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    cloud=LinearToSRGB(cloud);
                #endif
                half3 atmosphere=half3(.785h,.839h,.828h);
                half3 sky=lerp(atmosphere,cloud,smoothstep(-.02,.054,elevation)*.96h);
                half sun=pow(saturate(dot(d,normalize(half3(-.56h,.16h,.52h)))),6);
                sky+=sun*half3(.10h,.054h,.009h);
                sky=lerp(sky,half3(.088h,.216h,.476h),smoothstep(.344,.80,elevation));
                #ifndef UNITY_COLORSPACE_GAMMA
                    sky=SRGBToLinear(sky);
                #endif
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
