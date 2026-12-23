Shader "Populous/Trial sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct V { float4 position:SV_POSITION; float3 direction:TEXCOORD0; };
            float _StudyTime;
            V Vert(float3 position:POSITION)
            {
                V o;
                o.position=TransformObjectToHClip(position);
                o.direction=position;
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float value(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 Frag(V p):SV_Target
            {
                float3 d=normalize(p.direction);
                half3 sky=lerp(half3(.58,.79,.81),half3(.98,.89,.66),smoothstep(-.08,.07,d.y));
                sky=lerp(sky,half3(.30,.62,.82),smoothstep(.04,.35,d.y));
                sky=lerp(sky,half3(.11,.29,.57),smoothstep(.27,.86,d.y));
                float2 c=d.xz/max(.045,d.y+.08)+_StudyTime*.003;
                float billow=value(c*1.3)+.32*value(c*4)+.12*value(c*8);
                half cloud=smoothstep(.67,.82,billow)*smoothstep(.025,.12,d.y);
                sky=lerp(sky,half3(1,.97,.84),cloud*.67);
                float light=saturate(dot(d,normalize(float3(-.53,.29,-.84))));
                sky+=half3(.40,.215,.09)*pow(light,13)+half3(.7,.6,.42)*smoothstep(.998,.9986,light);
                #ifndef UNITY_COLORSPACE_GAMMA
                    sky=SRGBToLinear(sky);
                #endif
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
