Shader "Populous/Sun portrait"
{
    Properties { _Paint ("Albedo", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "SunMaterials.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4x4 _View, _Body;
        float4x4 _Headdress[5];
        float _Sway;
        float4 _Act,_Gaze,_State;
        float _Surge;
        float _Width, _Clock, _Sample;
        CBUFFER_END
        half4 Finish(half3 pigment)
        {
            #ifndef UNITY_COLORSPACE_GAMMA
                pigment=SRGBToLinear(pigment);
            #endif
            return half4(pigment,1);
        }
        float4 Canvas(float2 xy,float depth)
        {
            #if UNITY_UV_STARTS_AT_TOP
                xy.y=-xy.y;
            #endif
            #if !UNITY_REVERSED_Z
                depth=1-depth;
            #endif
            return float4(xy,depth,1);
        }
        ENDHLSL
        Pass
        {
            ZTest Always
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            struct Pixel { float4 position:SV_POSITION;float2 uv:TEXCOORD0; };
            Pixel Vert(uint id:SV_VertexID)
            {
                Pixel p;
                p.uv=float2((id<<1)&2,id&2)*2-1;
                p.position=Canvas(p.uv,0);
                return p;
            }
            half4 Frag(Pixel p):SV_Target
            {
                float2 q=p.uv-float2(0,.075);
                float d=length(q);
                float theta=atan2(q.y,q.x);
                float ray=cos(theta*18+sin(_Clock*.96)*.8);
                half3 night=half3(.067,.081,.202);
                half3 water=half3(.12,.43,.59);
                half3 dawn=half3(.984,.59,.132);
                half3 color=lerp(night,water,saturate(1.40-d-.41*q.y+.11*ray));
                color=lerp(color,dawn,pow(saturate(1.24-d+.076*ray+.16*q.y),2));
                color+=dawn*.56*saturate(1-abs(d-.837)*72);
                color+=half3(.66,.63,.49)*(.31*pow(saturate(.49+.51*ray),4)*saturate(1.26-d));
                color*=.83;
                color=lerp(color,half3(.86,.15,.03),saturate(_State.x));
                color+=half3(.34,.62,.95)*_Surge*saturate(1-.58*d);
                return Finish(color);
            }
            ENDHLSL
        }
        Pass
        {
            ZTest LEqual
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
            struct Vertex
            {
                float3 vertex:POSITION;float3 normal:NORMAL;half4 tint:COLOR;
                float2 uv:TEXCOORD0;float2 joint:TEXCOORD1;
                float3 speak:TEXCOORD2;float3 blink:TEXCOORD3;float3 focus:TEXCOORD4;
                float3 surprise:TEXCOORD5;float3 left:TEXCOORD6;float3 right:TEXCOORD7;
            };
            struct Pixel { float4 position:SV_POSITION;float3 normal:TEXCOORD0;float2 uv:TEXCOORD1;half4 tint:COLOR;float3 pos:TEXCOORD2; };
            Pixel Vert(Vertex v)
            {
                Pixel p;
                float3 local=v.vertex-float3(0,.815,.008);
                if(_Gaze.z>.5)
                {
                    float weights[5]={v.speak.x,v.speak.y,v.speak.z,v.blink.x,v.blink.y};
                    float3 fixedPoint=local;
                    float3 fixedNormal=v.normal;
                    [unroll] for(int k=0;k<5;k++)
                    {
                        float4x4 q=_Headdress[k];
                        local+=(mul(q,float4(fixedPoint,1)).xyz-fixedPoint)*weights[k];
                        v.normal+=(mul((float3x3)q,fixedNormal)-fixedNormal)*weights[k];
                    }
                }
                else local+=v.speak*_Act.x+v.blink*_Act.y+v.focus*_Act.z+
                    v.surprise*_Act.w+v.left*_Gaze.x+v.right*_Gaze.y;
                float3x3 pose=lerp((float3x3)_Body,(float3x3)_View,v.joint.x);
                p.pos=mul(pose,local);
                p.pos.y+=_Sway*.003*sin(2.65*_Clock+_Gaze.w*7)-.065;
                p.pos.z-=.035;
                float2 screen=p.pos.xy*float2(-2,2)*(1+.53*p.pos.z)/_Width;
                p.position=Canvas(screen,.5+p.pos.z*.96);
                p.normal=mul(pose,v.normal);
                p.uv=v.uv;p.tint=v.tint;
                return p;
            }
            half4 Frag(Pixel p):SV_Target
            {
                half3 tex=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,p.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    tex=LinearToSRGB(tex);
                #endif
                half3 ink=lerp(p.tint.rgb,tex,(1-p.tint.a)*_Sample);
                Garment material=ClothAndMetal(p.uv,p.tint.a);
                ink=HandPaint(ink,material);
                half3 n=normalize(p.normal);
                n=n.z<0?-n:n;
                half3 light=normalize(half3(.75,.78,.48));
                half3 sky=normalize(half3(-.92,.53,-.24));
                half3 sun=normalize(half3(.96,.22,-.45));
                half rim=pow(1-saturate(n.z),2);
                half metal=material.metal+.69*material.stone;
                half3 tint=lerp(half3(.49,.49,.71),half3(1.29,1.22,1.12),smoothstep(-.13,.87,dot(n,light)));
                half3 result=SurfaceLight(material,ink,ink*tint,n,half3(0,0,1),light,1);
                result+=half3(.31,.64,.97)*(rim*.71+.21)*saturate(dot(n,sky));
                result+=half3(.98,.54,.18)*(rim+.15)*saturate(dot(n,sun));
                half glint=pow(saturate(1-abs(dot(p.pos,float3(4.1,3.2,.64))-.84*sin(1.83*_Clock))),7);
                result+=metal*glint*half3(.21,.20,.114);
                half spirit=saturate(max(_State.z,_State.y)*.65);
                half gray=dot(result,half3(.27,.62,.11));
                result=lerp(result,half3(.42,.77,1.07)*(gray+.25),spirit);
                result+=half3(.91,.16,.01)*(rim*.91+.21)*(_State.x+.76*_State.w);
                result+=half3(.33,.62,.85)*_Surge*(rim+.19)*(.44+.56*saturate(n.x-n.y));
                result*=.67+.33*smoothstep(-.168,-.07,p.pos.y);
                return Finish(result);
            }
            ENDHLSL
        }
    }
}
