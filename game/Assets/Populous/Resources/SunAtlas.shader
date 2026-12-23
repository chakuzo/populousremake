Shader "Hidden/Island/SunAtlas"
{
    Properties
    {
        [NoScaleOffset] _Hills ("Meadow and stone", 2D) = "black" {}
        [NoScaleOffset] _Coast ("Shore distance", 2D) = "black" {}
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Atlas
            #include "UnityCG.cginc"

            #include "SunHills.hlsl"
            sampler2D _Coast;
            float4 _Eye;
            float4 _Stage;
            float _Clock;

            float Hash(float2 p)
            {
                float3 q=frac(float3(p.xyx)*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            float SoftNoise(float2 p)
            {
                float2 cell=floor(p); float2 t=frac(p);
                t=t*t*(3.-2.*t);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),t.x),
                    lerp(Hash(cell+float2(0,1)),Hash(cell+1),t.x),t.y);
            }
            float SkyCloud(float2 p)
            {
                const float2x2 turn=float2x2(1.65,-1.36,1.36,1.65);
                float a=.5*SoftNoise(p);
                p=mul(turn,p);
                a+=.27*SoftNoise(p);
                p=mul(turn,p);
                a+=.16*SoftNoise(p);
                return a+.07*SoftNoise(mul(turn,p));
            }
            float3 Stars(float2 p,float size,float density)
            {
                float2 cell=floor(p);
                float born=Hash(cell);
                if(born<density)return 0;
                float2 d=frac(p)-.28-.44*float2(Hash(cell+3),Hash(cell+7));
                float f=length(d)*size;
                float pin=1-smoothstep(.32,1.16,f);
                float glow=exp2(-1.4*f);
                float pulse=.8+.2*sin(_Clock*(.73+2*born)+born*1270);
                return lerp(float3(.5,.86,1),float3(1,.85,.52),step(.83,Hash(cell+4)))*pulse*(pin+.45*glow);
            }
            float3 Space(float2 p)
            {
                float2 u=float2(p.x,p.y-p.x*.23);
                float mist=SkyCloud(u*2.3+float2(.003*_Clock,0));
                float band=exp2(-abs(u.y+.22+.61*mist-.25*u.x)*3.35);
                float3 sky=lerp(float3(.016,.039,.09),float3(.071,.134,.23),saturate(mist));
                sky+=lerp(float3(.13,.16,.38),float3(.063,.38,.46),saturate(.62-p.x*.31))*band*(.12+pow(mist,2.1));
                sky+=Stars(p*20+4,13,.86)+Stars(p*63.2+20,7,.935)*.55;
                return sky;
            }
            float3 Surface(float3 normal)
            {
                float2 tile=_Eye.xy+normal.xy*(_Eye.z/(1+normal.z));
                float2 uv=(tile+1)*_Eye.w;
                float4 hill=tex2Dlod(_Hills,float4(uv,0,0));
                float grain=SoftNoise(tile*2.7)-.5;
                float coast=(tex2Dlod(_Coast,float4(uv,0,0)).r*255-128)/18+.21*grain;
                float3 land=Hillside(hill,coast,grain);
                float3 sea=lerp(float3(.025,.22,.355),float3(.08,.77,.755),exp2(min(0,coast)*.62));
                float stripe=sin(coast*8+_Clock*1.73+grain*3);
                sea+=.038*stripe*smoothstep(-3,0,coast)+.022*grain;
                sea+=.22*(1-smoothstep(.0,.23,abs(coast+.48)));
                float3 base=lerp(sea,land,smoothstep(-.11,.11,coast));
                float3 light=normalize(float3(-.54,.69,.85));
                float sun=dot(normal,light);
                float glare=pow(saturate(dot(normal,normalize(light+float3(0,0,1)))),36.);
                float fresnel=pow(1-normal.z,3.15);
                base*=(.55+.58*saturate(sun))*lerp(float3(.66,.78,1),float3(1.15,1.08,.98),saturate(sun+.22));
                base+=float3(.45,.54,.56)*glare*.57*(1-smoothstep(-.24,.02,coast));
                float cloud=SkyCloud(tile*.128+float2(.019,.009)*_Clock);
                float vapour=smoothstep(.47,.78,cloud)*smoothstep(.1,.81,1-normal.z);
                base=lerp(base,float3(.77,.91,.96),vapour*.61);
                return lerp(base,float3(.29,.91,1),fresnel*.81)+float3(.13,.19,.2)*pow(1-normal.z,10.);
            }
            half4 Atlas(v2f_img i):SV_Target
            {
                float2 p=(i.uv-_Stage.xy)*_Stage.zw;
                float r=length(p);
                float aa=max(fwidth(r),.00068);
                float3 col=0;
                if(r>=1.-aa)
                {
                    col=Space(p);
                    col+=float3(.071,.37,.52)*exp2(-abs(r-1)*12)*.64;
                    col+=float3(.29,.77,1)*exp2(-abs(r-1)*84)*.64;
                    col+=float3(.95,.76,.37)*(.4*(1-smoothstep(aa*.12,aa*1.6,abs(r-1.064))));
                    float marks=abs(frac(atan2(p.y,p.x)*19.098593+.5)-.5);
                    col+=float3(.86,.65,.32)*(1-smoothstep(0,.139,marks))*step(1.066,r)*step(r,1.082);
                }
                if(r<=1.+aa)
                {
                    float3 sphere=Surface(float3(p,sqrt(saturate(1.-r*r))));
                    col=lerp(sphere,col,smoothstep(1.-aa,1.+aa,r));
                }
                // IMGUI composites this sRGB target after camera post-processing.
                return half4(col,1);
            }
            ENDCG
        }
    }
}
