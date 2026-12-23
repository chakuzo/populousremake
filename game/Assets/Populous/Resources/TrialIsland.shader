Shader "Populous/Trial island"
{
    Properties { _Mode("Surface",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../Trial/TrialSurface.hlsl"
            struct In { float4 position:POSITION; half3 normal:NORMAL; half4 pigment:COLOR; };
            struct V { float4 position:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; half4 tint:COLOR; };
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                       lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            V Vert(In v)
            {
                V o;
                o.world=GardenPosition(TransformObjectToWorld(v.position.xyz),v.pigment.a);
                o.position=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.tint=v.pigment;
                return o;
            }
            half3 water(float2 p)
            {
                float t=_StudyTime*.31;
                float n=noise(p*1.16+.23*t);
                float r=length(p)+n*.65-.24;
                float band=sin(5.1*(r-t)+n*2)*.5+.5;
                float broad=noise(p*float2(.28,.82)+float2(t*.18,-t*.29));
                float glint=noise(p*float2(1.9,7)+float2(t*.52,-t*.57));
                half3 tone=lerp(half3(.15,.67,.63),half3(.055,.29,.46),smoothstep(10,29,r));
                tone=lerp(tone,half3(.23,.75,.73),broad*.42);
                half foam=smoothstep(.80,.97,band*.73+.40*glint)*(1-smoothstep(11,14,r));
                tone=lerp(tone,half3(.80,.97,.9),foam);
                tone+=half3(.74,.81,.78)*smoothstep(.77,.84,glint+.09*broad)*.46;
                return tone;
            }
            half4 Frag(V p):SV_Target
            {
                float2 xz=p.world.xz;
                float3 eye=GetWorldSpaceNormalizeViewDir(p.world);
                float depth=distance(_WorldSpaceCameraPos,p.world);
                GardenCutaway(p.world);
                float r=length(xz);
                half3 ink=p.tint.rgb;
                if (_Mode>1.5)
                {
                    ink=water(xz);
                }
                else
                {
                    half3 n=normalize(p.n);
                    n=dot(n,eye)<0?-n:n;
                    half light=saturate(.34+.76*dot(n,half3(-.51,.76,-.40)));
                    float3 p3=p.world;
                    float2 br=p3.xz+float2(.55,.34)*p3.y;
                    float brush=.54*noise(br*2.8)+.26*noise(br*6.8)+.20*noise(br*17);
                    if (_Mode>.5)
                    {
                        float patches=noise(xz*.4)+.35*noise(xz*1.55);
                        half grass=smoothstep(.51,.87,patches)*smoothstep(1.9,7.8,r);
                        ink=lerp(half3(.404,.42,.407),half3(.486,.49,.433),noise(xz*.79));
                        ink=lerp(ink,lerp(half3(.23,.35,.21),half3(.49,.57,.28),brush),grass);
                        ink=lerp(ink,half3(.81,.69,.46),smoothstep(9.3,10.61,r+noise(xz)));
                        ink*=1-.096*smoothstep(8.7,9.6,r);
                    }
                    float4 coord=TransformWorldToShadowCoord(p.world);
                    half shadow=GetMainLight(coord).shadowAttenuation;
                    half3 ambient=half3(.70,.78,.86);
                    half3 sun=half3(1.15,1.11,1.02);
                    half3 shade=lerp(ambient,sun,light);
                    half3 lighted=ink*shade*(.865+.255*brush);
                    ink=lerp(lighted*half3(.63,.72,.82),lighted,shadow);
                    ink+=half3(.05,.066,.072)*pow(1-saturate(dot(n,eye)),4)*saturate(.41+n.y);
                    if (p.tint.a>.45 && p.tint.a<.59) ink=p.tint.rgb*(.94+.055*sin(_StudyTime*2+p.world.z));
                }
                half fog=1-exp(-.038*max(0,depth-max(8,_StudyDistance)));
                ink=lerp(ink,half3(.575,.77,.795),fog);
                #ifndef UNITY_COLORSPACE_GAMMA
                    ink=SRGBToLinear(ink);
                #endif
                return half4(ink,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex StudyVertex
            #pragma fragment StudyDepth
            #define STUDY_SCENERY 1
            #include "../Trial/TrialDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex StudyVertex
            #pragma fragment StudyDepth
            #define STUDY_SCENERY 1
            #include "../Trial/TrialDepth.hlsl"
            ENDHLSL
        }
        UsePass "Populous/Shaman sculpt/ShadowCaster"
    }
}
