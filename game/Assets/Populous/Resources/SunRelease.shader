Shader "Hidden/Island/SunRelease"
{
    Properties { _MainTex ("Portraits", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment ReleaseSeal
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Hue, _Frame;
            float _Age;

            float Hash(float2 p)
            {
                float3 a=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }

            float Smoke(float2 p)
            {
                float2 v=floor(p);
                float2 t=smoothstep(0,1,frac(p));
                return lerp(lerp(Hash(v),Hash(v+float2(1,0)),t.x),
                    lerp(Hash(v+float2(0,1)),Hash(v+1),t.x),t.y);
            }

            float Band(float x,float width)
            {
                return 1-smoothstep(0,width,abs(x));
            }

            // Each irregular piece leaves on its own beat. The bright
            // fracture travels towards the receiving tribe on the left.
            float2 Fracture(float2 p)
            {
                float2 grid=floor(p),f=frac(p),dist=10;
                float seed=0;
                [unroll] for(int i=-1;i<=1;i++)
                [unroll] for(int j=-1;j<=1;j++)
                {
                    float2 d=float2(i,j);
                    float h=Hash(grid+d);
                    float2 w=d+.13+.74*float2(h,Hash(grid+d+43.1))-f;
                    float ds=dot(w,w);
                    if(ds<dist.x){dist.y=dist.x;dist.x=ds;seed=h;}
                    else dist.y=min(ds,dist.y);
                }
                return float2(seed,sqrt(dist.y)-sqrt(dist.x));
            }

            float4 ReleaseSeal(v2f_img input) : SV_Target
            {
                float arrival=smoothstep(0,2.9,_Age);
                float farewell=smoothstep(11,23,_Age);
                float bounce=1+.12*Band(_Age-2.6,2.8)-.13*(1-arrival);
                float2 p=(input.uv-.5)*2/bounce;
                float r=length(p),a=atan2(p.y,p.x+.00001);
                if(r>.996) return 0;

                float3 light=lerp(float3(1,.83,.48),float3(1,.31,.13),_Hue.w);
                float3 colour=_Hue.rgb;
                float3 ivory=float3(1,.975,.86);
                float beat=Band(_Age-2.25,3.45)+.77*Band(_Age-13.6,3.7);
                float rays=pow(abs(cos(15*a+.19*_Age)),8);
                float petals=pow(abs(cos(6*a)),8);
                float f=Smoke(p*10-.15*_Age)+.51*Smoke(p*19+.093*_Age);
                float plume=pow(saturate(1-abs(r-.465)*2.65),2);
                float aurora=plume*(.5+.6*f+rays*1.12+petals*.65+beat*.65);
                float ripple=Band(r-(.40+.5*saturate(_Age/10)),.012)*(1-smoothstep(2,10,_Age));
                float alpha=saturate(plume*1.35 + (.23+.7*beat)*rays*Band(r-.58,.37)+ripple*.7);
                float3 rgb=colour*aurora + light*(ripple+.45*rays*plume) + ivory*pow(1-saturate(abs(p.y)*23),5)*Band(r-.49,.5)*beat;
                float skirt=saturate((.563-r)*80);
                rgb=lerp(rgb,float3(.052,.035,.021),skirt);
                alpha=max(alpha,skirt);

                if(r<.59)
                {
                    float rings=Band(r-.554,.013)+Band(r-.513,.008)+Band(r-.476,.017);
                    float inlay=Band(r-.535,.019)*pow(abs(cos(18*a)),3);
                    float sparkle=.46+.37*cos(2*a+1.1)+.73*pow(abs(sin(a*2-_Age*.27)),14);
                    rgb+=light*(rings*(sparkle+.34)+inlay)+colour*Band(r-.494,.014);
                    float gem=abs(r-.535)+.37*abs(sin(a*4));
                    rgb=lerp(rgb,ivory,1-smoothstep(.012,.03,gem));
                    if(r<.47)
                    {
                        float2 uv=(p*.985+.5)*_Frame.zw+_Frame.xy;
                        float4 portrait=tex2Dlod(_MainTex,float4(uv,0,0));
                        float3 mask=lerp(.09*colour,LinearToGammaSpace(portrait.rgb),portrait.a);
                        float fall=1-.38*smoothstep(.29,.47,r);
                        rgb=mask*fall+.2*colour*smoothstep(.34,.47,r);
                        rgb+=ivory*beat*.24+light*Band(p.x-p.y-1.36+.26*_Age,.17)*.36;
                    }

                    float2 chip=Fracture(p*10.6);
                    float timing=14.55-5.5*p.x-2.8*p.y+5.3*(chip.x-.46)+.9*(f-.76);
                    float split=_Age-timing;
                    float seam=1-smoothstep(.002,.039,chip.y);
                    rgb+=ivory*seam*smoothstep(-7,-1,split)+
                        (colour+light)*Band(split+.36,1.75);
                    alpha*=1-smoothstep(-.12,1.1,split);
                }
                alpha*=arrival*(1-farewell)*saturate(12*(.99-r));
                return float4(GammaToLinearSpace(saturate(rgb)),alpha);
            }
            ENDCG
        }
    }
}
