Shader "Suncrest/Kilnwing"
{
    Properties
    {
        _Sigil ("Crest", Vector) = (.19,.47,.82,1)
        _Flight ("Breath, impact, targeting, cinders", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Sunlight.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Sigil;
            half4 _Flight;
        CBUFFER_END
        struct A {float3 pos:POSITION; float3 n:NORMAL; half4 c:COLOR; float4 grain:TEXCOORD0;};
        struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; half3 c:COLOR; half fog:TEXCOORD2; float4 grain:TEXCOORD3;};
        V Vertex(A a)
        {
            V o;
            o.world=TransformObjectToWorld(a.pos);
            o.pos=TransformWorldToHClip(o.world);
            o.n=TransformObjectToWorldNormal(a.n);
            o.c=a.c.rgb;
            o.grain=a.grain;
            o.fog=ComputeFogFactor(o.pos.z);
            return o;
        }
        // Engraved lines fade below a pixel. Otherwise high-frequency details
        // crawl as a wing folds or the camera pulls up into a strategic view.
        float Stroke(float d,float width)
        {
            float aa=max(.001,.68*fwidth(d));
            return 1-smoothstep(width-aa,width+aa,abs(d));
        }
        float Brushed(float a)
        {
            return sin(a)*(1-smoothstep(.87,3.7,fwidth(a)));
        }
        half4 Fragment(V i):SV_Target
        {
            float2 uv=i.grain.xy;
            float u=uv.x,v=uv.y;
            int type=(int)(i.grain.z+.5);
            half3 base=i.c;
            half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
            half3 n=normalize(i.n);
            if(dot(eye,n)<0)n=-n;
            Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
            half3 light=sun.direction;
            half shadow=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.world));
            half nl=dot(n,light);
            half lambert=smoothstep(-.54,.92,nl);
            half fresnel=pow(1-saturate(dot(n,eye)),3.4);
            half nh=saturate(dot(n,normalize(light+eye)));
            half3 brass=half3(1,.65,.263);
            half3 heat=half3(0,0,0);
            half gloss=.093;
            half polish=29;
            if(type==0)
            {
                float2 tiles=i.grain.w>.67?uv:uv*float2(9,6);
                float q=frac(tiles.x+.5*floor(tiles.y))-.5;
                float t=frac(tiles.y);
                float d=t-.125-.82*q*q;
                float weight=1-smoothstep(.21,.81,fwidth(tiles.x)+fwidth(tiles.y));
                float pattern=.147*Stroke(d-.107,.066)-.32*Stroke(d,.049)-.08*abs(q);
                base*=1+weight*pattern;
                gloss+=.051*weight;
            }
            else if(type==1)
            {
                base*=.993+.072*Brushed(v*97+1.38*sin(u*18.85))+.034*Brushed(u*151.0);
                gloss=.17;
                polish=18;
            }
            else if(type==2)
            {
                // Woven tendons run outwards from each knuckle. Transmitted
                // light through the web keeps both sides readable on a bank.
                float bay=i.grain.w;
                float edge=min(u,1-u);
                float arc=sin(u*PI);
                float vein=u*86+1.8*sin(v*8+bay)+.6*sin(v*19+u*21);
                float tendon=Brushed(vein)+.51*Brushed(vein*2.7+v*14);
                float fold=Brushed((u+.054*sin(v*4))*27);
                base*=.98+.076*tendon+.056*fold-.27*exp2(-edge*33);
                float hem=1-smoothstep(.014,.055,1-v);
                base=lerp(base,half3(.976,.47,.132),.78*hem);
                float border=v-.798+.111*arc;
                base*=1-.21*Stroke(border,.032);
                base+=brass*(.155*Stroke(border-.058,.009)+.26*hem);
                if(bay>1.5&&bay<3.5)
                {
                    float k=abs(u-.5)+abs((v-.55)*1.79);
                    float motif=Stroke(k-.225,.026);
                    float signet=1-smoothstep(.094,.156,k);
                    base=lerp(base,_Sigil.rgb*1.18,signet);
                    base=lerp(base,brass,motif*.67);
                }
                float through=saturate(dot(-light,eye)*.72+.31);
                heat+=half3(1,.198,.031)*v*arc*(.086+.337*through+.11*_Flight.x);
                heat+=half3(.25,.075,.017)*hem;
                gloss=.062;
                polish=11;
            }
            else if(type==3)
            {
                gloss=.22;
                polish=36;
                base*=1+.055*Brushed(74*u-3.7*v);
            }
            else if(type==4 || type==6)
            {
                heat=(type==4?lerp(half3(.35,.042,.016),half3(1.58,.716,.163),_Flight.x):
                    half3(1.36,.712,.212));
            }
            else if(type==5)
            {
                base=_Sigil.rgb*lerp(.66,1.31,v);
                heat+=base*.083;
                gloss=.163;
            }
            else if(type==8 || type==9)
            {
                float band=pow(saturate(.53+.47*reflect(-eye,n).y),5);
                base=base*(.72+.54*band)+brass*.072;
                gloss=type==8?.385:.218;
                polish=48;
            }
            half3 fill=lerp(half3(.556,.532,.73),half3(1.18,1.053,.952),lambert);
            half3 spec=lerp(half3(.94,.91,1),half3(1,.663,.327),type==8 || type==9 ? .86:.09);
            half3 c=base*fill*(.67+.33*shadow);
            c+=spec*pow(nh,polish)*gloss*shadow;
            c*=Daylight(i.world,i.pos);
            c+=lerp(half3(.201,.272,.44),half3(.726,.465,.273),lambert)*fresnel*(.4+.46*saturate(n.y));
            c+=ReflectedFire(i.world,n,base)+heat;
            c+=half3(.971,.396,.095)*_Flight.y*(.43+fresnel*.58);
            c+=_Flight.z*(.058+.82*fresnel)*half3(1,.621,.28);
            c=lerp(c,half3(.213,.104,.128)+heat*.392+brass*fresnel,_Flight.w);
            #ifndef UNITY_COLORSPACE_GAMMA
                c=SRGBToLinear(max(0,c));
            #endif
            return half4(MixFog(c,i.fog),1);
        }
        ENDHLSL
        Pass
        {
            Name "Fire and bone"
            Tags { "LightMode"="UniversalForwardOnly" }
            Stencil { Ref 2 WriteMask 2 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Blank
            half4 Blank(V i):SV_Target {return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Normals
            half4 Normals(V i):SV_Target
            {
                half3 n=normalize(i.n);
                return half4(dot(n,_WorldSpaceCameraPos-i.world)<0 ? -n:n,0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Shadow
            #pragma fragment Blank
            float3 _LightDirection;
            float4 Shadow(A a):SV_POSITION
            {
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(
                    TransformObjectToWorld(a.pos),TransformObjectToWorldNormal(a.n),_LightDirection)));
            }
            half4 Blank():SV_Target {return 0;}
            ENDHLSL
        }
    }
}
