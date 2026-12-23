Shader "Suncrest/Painted carvings"
{
    Properties
    {
        _Orchard ("Canopy paint", 2D) = "white" {}
        _Workshop ("Painted thatch, cedar, stone and cloth", 2D) = "white" {}
        _StoneInk ("Weathered basalt", 2D) = "white" {}
        _Devotion ("Prayer light", Float) = 0
        _Tone ("Tint", Color) = (1,1,1,1)
        _Lift ("Light", Float) = 0
        _Shelter ("Clear close views", Float) = 0
        _FocusInk ("Hover", Vector) = (0,0,0,0)
        [HideInInspector] _Bough ("Branch displacement", Vector) = (0,0,0,0)
        [HideInInspector] _Gust ("Swirling air", Vector) = (0,0,0,0)
        [HideInInspector] _GustFrom ("Previous gust", Vector) = (0,0,0,0)
        [HideInInspector] _Crown ("Canopy size", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_Orchard);
        SAMPLER(sampler_Orchard);
        TEXTURE2D(_Workshop);
        SAMPLER(sampler_Workshop);
        TEXTURE2D(_StoneInk);
        SAMPLER(sampler_StoneInk);
        CBUFFER_START(UnityPerMaterial)
        half _Devotion;
        half4 _Tone;
        half _Lift;
        float _Shelter;
        half4 _FocusInk;
        float4 _SurfaceBend;
        float4 _Bough, _Crown, _Gust, _GustFrom;
        CBUFFER_END
        #include "Sunlight.hlsl"
        float4 _Sightline;
        float _SightAmount;
        float3 _SightEye;

        // Same local height as World/Sightline.cs. Preserve a low, painted
        // section of the foreground wall and its cast shadow as a landmark.
        float2 Ceiling()
        {
            if(_Shelter<.5 || _SightEye.z<=0)return float2(10000,0);
            float3 pivot=TransformObjectToWorld(float3(0,0,0));
            float2 d=_Sightline.xy-pivot.xz;
            float along=dot(d,_Sightline.zw);
            float side=abs(d.x*_Sightline.w-d.y*_Sightline.z);
            float area=smoothstep(.22,.79,along)*(1-smoothstep(1.21,2.74,side-.14*along));
            return float2(pivot.y+.067+.109*max(0,along)+6.3*(1-_SightAmount*area),
                          _SightEye.z*smoothstep(-.61,-.17,along)*smoothstep(.52,1.03,length(d)));
        }
        struct A {float3 pos:POSITION; float3 n:NORMAL; half4 c:COLOR;float4 grain:TEXCOORD0;};
        struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; half4 c:COLOR; half fog:TEXCOORD2;float4 grain:TEXCOORD3;float2 clearance:TEXCOORD4;};
        float3 Location(A a)
        {
            float3 local=a.pos;
            if(_Crown.w>0)
            {
                float u=1-smoothstep(0,.372,_SunTime-_Crown.z);
                local*=1+_Crown.xyx*u;
            }
            float3 p=TransformObjectToWorld(local);
            if(_Bough.w>0)
            {
                // Bend the branches above the impact. The contact point,
                // roots and the picking surface at the base stay fixed.
                float t=max(0,_SunTime-_Bough.z);
                float h=max(0,local.y-.13);
                p.xz+=_Bough.xy*(h*h*sin(22*t)*exp2(-8.23*t));
            }
            if(_Gust.w>0)
            {
                float h=max(0,local.y-.07);
                float age=max(0,_SunTime-_Gust.z);
                float2 gust=lerp(_GustFrom.xy,_Gust.xy,smoothstep(0,.084,age));
                float releaseAge=max(0,age-.10);
                float load=cos(8.1*releaseAge)*exp2(-4.6*releaseAge);
                float sway=sin(12.2*_SunTime+.89*p.x-1.47*p.z-2.9*h);
                float2 wind=(gust*(.26+.046*sway)+
                    float2(-gust.y,gust.x)*(.074*sway))*load*h*(.46+.42*h);
                p.xz+=wind;
                p.y-=dot(wind,wind)*.46;
            }
            if(_SurfaceBend.w>0)
            {
                float2 d=p.xz-_SurfaceBend.xy;
                p.y-=dot(d,d)*_SurfaceBend.z;
            }
            // The alpha channel labels foliage and luminous stones. It is
            // never coverage. Wind bends the tips and leaves the trunk fixed.
            if(a.c.a<.54h)
            {
                float wave=dot(p.xz,float2(.73631,1.22718))-_SunTime*1.68;
                float flutter=sin(_SunTime*4.68+p.z*18.85+p.x*6.28);
                float bend=(.4+.6*saturate(a.pos.y))*(.54-a.c.a);
                p.xz+=float2(.073,.035)*bend*(sin(wave)+.33*sin(wave*3)+.25*flutter);
                p.y+=.012*bend*flutter;
            }
            else if(a.c.a>.545 && a.c.a<.61)
            {
                float free=saturate((a.c.a*255.0-140)/14);
                float phase=4.72*_SunTime-6.58*free+p.y*1.86+
                    dot(TransformObjectToWorld(float3(0,0,0)).xz,float2(.34,.79));
                float billow=.104*sin(phase)+.024*sin(phase*2.15+p.y*2);
                p+=TransformObjectToWorldDir(float3(0,0,1))*free*billow;
                p.y+=free*(.027*cos(phase)+.014*sin(phase*1.8));
            }
            else if(a.c.a>.704 && a.c.a<.766)
            {
                float height=saturate((a.c.a*255-181)/12);
                float phase=dot(p.xz,float2(8.57,7.33))-height*5.2+_SunTime*7.26;
                float flicker=sin(phase)+.43*sin(phase*1.978);
                p+=height*float3(.056*flicker,.047*flicker,.043*sin(phase*1.316));
                p.y+=height*height*(.087*cos(phase*.93)-.013);
            }
            return p;
        }
        V Vertex(A a)
        {
            V o;o.world=Location(a);
            o.clearance=Ceiling()-float2(o.world.y,0);
            o.pos=TransformWorldToHClip(o.world);
            o.n=TransformObjectToWorldNormal(a.n);
            o.c=a.c;
            o.grain=a.grain;
            o.fog=ComputeFogFactor(o.pos.z);
            return o;
        }
        half4 LeafPaint(float4 style)
        {
            half4 plant=SAMPLE_TEXTURE2D(_Orchard,sampler_Orchard,style.xy);
            clip(plant.a-.39h);
            #ifndef UNITY_COLORSPACE_GAMMA
                plant.rgb=LinearToSRGB(plant.rgb);
            #endif
            return plant;
        }
        void OpenSightline(V i)
        {
            float space=i.clearance.x;
            if(i.clearance.y>0)
            {
                float2 d=_Sightline.xy-i.world.xz;
                float depth=dot(d,_Sightline.zw);
                float span=abs(d.x*_Sightline.w-d.y*_Sightline.z);
                float strength=i.clearance.y*smoothstep(.012,.156,depth);
                float feather=max(0,span-.67);
                space=min(space,_SightEye.x+max(.068,(depth-.205)*_SightEye.y)+
                    6.3*(1-strength)+feather*feather*2.3-i.world.y);
            }
            if(space<.105)
            {
                float grain=frac(52.982*frac(dot(i.pos.xy,float2(.06711056,.00583715))));
                clip(space+.174*(grain-.5));
            }
        }
        // Blend a narrow overlap at each wrap of a painted swatch. Unlike a
        // reflected tile, the thatch always falls down the pitch of the roof.
        half3 WorkshopGrain(float2 quadrant,float2 local)
        {
            float2 cell=frac(local)*.856;
            float2 seam=1-smoothstep(0,.144,cell);
            float2 uv=quadrant*.5+.013+cell*.474;
            float2 dx=ddx(local)*.406,dy=ddy(local)*.406;
            const float span=.405744;
            half3 ink=SAMPLE_TEXTURE2D_GRAD(_Workshop,sampler_Workshop,uv,dx,dy).rgb;
            if(seam.x>0)
                ink=lerp(ink,SAMPLE_TEXTURE2D_GRAD(_Workshop,sampler_Workshop,uv+float2(span,0),dx,dy).rgb,seam.x);
            if(seam.y>0)
            {
                half3 edge=SAMPLE_TEXTURE2D_GRAD(_Workshop,sampler_Workshop,uv+float2(0,span),dx,dy).rgb;
                if(seam.x>0)
                    edge=lerp(edge,SAMPLE_TEXTURE2D_GRAD(_Workshop,sampler_Workshop,uv+float2(span,span),dx,dy).rgb,seam.x);
                ink=lerp(ink,edge,seam.y);
            }
            return ink;
        }
        half4 Fragment(V i):SV_Target
        {
            OpenSightline(i);
            half3 n=normalize(i.n);
            half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
            n=dot(n,eye)<0 ? -n:n;
            float4 coord=TransformWorldToShadowCoord(i.world);
            Light key=GetMainLight(coord);
            half light=smoothstep(-.48h,.87h,dot(n,key.direction));
            half leaf=1-step(.54h,i.c.a);
            light=lerp(light,.73h*light+.31h,leaf);
            half shine=pow(saturate(dot(normalize(eye+key.direction),n)),24);
            half side=pow(1-saturate(dot(n,eye)),3)*saturate(.63+n.y);
            half3 ink=i.c.rgb*_Tone.rgb;
            float kind=round(i.grain.z);
            if(kind< -2.5)
            {
                float2 uv=.012+.476*abs(frac(i.grain.xy*.5)*2-1);
                half3 grain=SAMPLE_TEXTURE2D_GRAD(_StoneInk,sampler_StoneInk,uv,
                    ddx(i.grain.xy)*.476,ddy(i.grain.xy)*.476).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    grain=LinearToSRGB(grain);
                #endif
                half tone=dot(grain,half3(.305,.562,.133));
                ink*=clamp(.978+2.47*(tone-.411),.37,1.46);
                ink*=.8+.2*smoothstep(.17,.69,i.grain.y);
                shine*=.12;
                side*=.45;
            }
            else if(kind>4.5)
            {
                half3 canopy=LeafPaint(i.grain).rgb;
                half tone=dot(canopy,half3(.28,.58,.14));
                half3 cool=canopy*half3(.88,.95,.92)+half3(.025,.044,.089);
                half3 warm=lerp(half3(.29,.075,.092),half3(1.16,.58,.12),smoothstep(.116,.85,tone));
                half3 hue=lerp(cool,warm,saturate(kind-5));
                ink*=lerp(hue,half3(.82,.77,.579)*tone,.345)*.918;
                side*=.35h;
                shine*=.25h;
            }
            else if(kind>.5)
            {
                float2 tile=float2((kind==2 || kind==4)?1:0,kind>2.5?0:1);
                half3 grain=WorkshopGrain(tile,i.grain.xy);
                #ifndef UNITY_COLORSPACE_GAMMA
                    grain=LinearToSRGB(grain);
                #endif
                half grey=dot(grain,half3(.28,.56,.16));
                half balance=kind<1.5?.65:(kind<2.5?.38:(kind<3.5?.64:.77));
                half contrast=clamp(grey/balance,.44,1.43);
                ink*=lerp(1,contrast,kind>3.5?.71:.93);
                if(kind<1.5)
                {
                    // Separate the warm sunlit tips from the deep grey at a join.
                    ink=lerp(ink,grain*(.385+.789*ink),.421);
                    ink*=half3(1.045,.99,.957);
                }
                if(kind>2.5 && kind<3.5)
                {
                    // Sand and small chips in the render show through the limewash.
                    // Follow the mesh UVs even as a damaged section falls.
                    float2 p=i.grain.xy*1.63;
                    float2 uv=.012+.476*abs(frac(p*.5)*2-1);
                    half3 stone=SAMPLE_TEXTURE2D_GRAD(_StoneInk,sampler_StoneInk,uv,ddx(p)*.476,ddy(p)*.476).rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        stone=LinearToSRGB(stone);
                    #endif
                    half dent=dot(stone,half3(.306,.572,.122))-.432;
                    ink*=clamp(.981+1.1*dent+.62*(grey-.669),.582,1.26);
                    ink*=half3(1.052,1.026,.964);
                    shine*=.19;
                    side*=.39;
                }
                if(kind>1.5 && kind<2.5)ink=lerp(ink,grain,.22);
            }
            half3 lit=ink*lerp(half3(.5,.584,.699),half3(1.174,1.112,1.029),light);
            lit+=half3(.108,.155,.179)*side+half3(.10,.094,.083)*shine*light;
            lit*=lerp(half3(.59,.663,.74),1.0,lerp(key.shadowAttenuation,1,GetMainLightShadowFade(i.world)));
            lit*=Daylight(i.world,i.pos);
            lit+=ReflectedFire(i.world,n,ink);
            lit*=lerp(1,kind>2.5 && kind<3.5 ? half3(.76,.712,.692):half3(.672,.667,.707),saturate(i.grain.w));
            if(kind< -2.5)
            {
                if(kind< -3.5)
                    lit=lerp(lit,half3(1.8,1.123,.391)+.33*ink,_Devotion);
            }
            else if(kind< -1.5)
            {
                // The wide dark band and the narrow skylight move in
                // opposite directions on the bevels of hammered brass.
                half3 ray=reflect(-eye,n);
                half sky=smoothstep(-.08,.72,ray.y);
                half band=exp2(-68.0*(ray.y-.08)*(ray.y-.08));
                half glint=pow(saturate(dot(ray,key.direction)),37);
                half soft=pow(saturate(dot(ray,key.direction)),4);
                half grain=sin(i.grain.y*51+i.grain.x*8.5)*saturate(1-fwidth(i.grain.y)*14);
                lit=lit*(.835+.117*sky+.038*grain)+ink*(.142*sky+.076*soft);
                lit+=half3(1,.915,.735)*(.16*band+.64*glint)*key.shadowAttenuation;
            }
            else if(kind<-.5)
            {
                // Warm light behind the lattice. Local UVs keep the falloff
                // and the woven reed pattern anchored to their frames.
                float2 v=i.grain.xy*2-1;
                half wick=sin(_SunTime*2.67+i.world.z*1.75)+.37*sin(_SunTime*6.33+i.world.x);
                half2 centre=half2(.097*wick,-.15+.035*wick);
                half core=exp2(-2.04*dot(v-centre,v-centre));
                half shade=1-smoothstep(.71,1,max(abs(v.x),abs(v.y)));
                half weave=cos(v.x*52.0)*saturate(1-fwidth(v.x)*18);
                half3 amber=lerp(half3(.59,.228,.109),half3(1.35,.765,.255),.53+.47*shade);
                half3 flame=half3(1.56,1.198,.625);
                lit=lerp(amber,flame,core)*(.95-.135*v.y+.039*wick+.045*weave)*_Tone.rgb;
            }
            else if(i.c.a>.704 && i.c.a<.766)
            {
                half core=1-saturate((i.c.a*255-181)/12);
                half heat=sin(i.world.x*8+i.world.z*12+_SunTime*9+core*7);
                lit=ink*(1.18+.115*heat)+half3(.59,.44,.146)*(core*core)+half3(.158,.072,.02)*side;
            }
            else if(i.c.a>.62 && i.c.a<.78)
                lit=ink*(1.015+.068*sin(_SunTime*2.7+i.world.z*3.14))+half3(.09,.055,.022);
            if(kind>=0 && i.c.a>.96 && i.c.a<.97)
            {
                half flare=pow(saturate(dot(normalize(eye+key.direction),n)),9);
                lit+=half3(.78,.62,.38)*(.68*flare+.24*side+.125*light)*key.shadowAttenuation;
            }
            lit+=half3(1,.84,.53)*_Lift;
            // A thin light over the outer faces follows moving and rocking roofs.
            half edgeGlow=pow(saturate(1-abs(dot(eye,n))),2.6);
            half sheen=.09+.49*edgeGlow+.038*sin(i.world.y*3-_SunTime*3.8);
            lit+=_FocusInk.rgb*sheen*_FocusInk.a;
            lit=lerp(lit,lit*half3(.75,.64,.57)+half3(.15,.106,.071),1-smoothstep(.01,.14,i.clearance.x));
            #ifndef UNITY_COLORSPACE_GAMMA
                lit=SRGBToLinear(max(0,lit));
            #endif
            return half4(MixFog(lit,i.fog),1);
        }
        ENDHLSL
        Pass
        {
            Name "Paint"
            Stencil { Ref 2 WriteMask 2 Comp Always Pass Replace }
            Tags { "LightMode"="UniversalForwardOnly" }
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
            half4 Blank(V i):SV_Target
            {
                OpenSightline(i);
                if(i.grain.z>4.5)LeafPaint(i.grain);
                return 0;
            }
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
                OpenSightline(i);
                if(i.grain.z>4.5)LeafPaint(i.grain);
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
            struct Skin { float4 p:SV_POSITION;float4 grain:TEXCOORD0; };
            Skin Shadow(A a)
            {
                Skin o;
                o.p=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(
                    Location(a),TransformObjectToWorldNormal(a.n),_LightDirection)));
                o.grain=a.grain;
                return o;
            }
            half4 Blank(Skin i):SV_Target
            {
                if(i.grain.z>4.5)LeafPaint(i.grain);
                return 0;
            }
            ENDHLSL
        }
    }
}
