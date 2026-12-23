Shader "Island/SunFire"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+25" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _SunTime;
            struct Input
            {
                float4 v : POSITION;
                float4 uv : TEXCOORD0;
                float4 tint : COLOR;
            };
            struct Output
            {
                float4 p : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 tint : COLOR;
            };
            Output Vert(Input v)
            {
                Output o;
                o.p=TransformObjectToHClip(v.v.xyz);
                o.tint=v.tint;
                o.uv=v.uv;
                return o;
            }
            float2 Mica(float2 p)
            {
                float3 h=frac(p.xyx*float3(.1271,.1337,.1431));
                h+=dot(h,h.yxz+17.11);
                return frac((h.xx+h.yz)*h.zy);
            }
            float Dust(float2 x)
            {
                float2 q=floor(x),f=frac(x);
                f=f*f*(3-2*f);
                return lerp(lerp(Mica(q).x,Mica(q+float2(1,0)).x,f.x),
                            lerp(Mica(q+float2(0,1)).x,Mica(q+1).x,f.x),f.y);
            }
            // One premultiplied pass. Absorption zero lights the scene additively,
            // absorption one covers the background (smoke, dust and stone chips).
            half4 Frag(Output i) : SV_Target
            {
                half2 xy=i.uv.xy;
                half r2=dot(xy,xy), y=abs(xy.y);
                half k=i.uv.z, a;
                if(k<.5h) {
                    half f=saturate(1-r2);
                    a=f*f*f*rcp(1+10*r2);
                } else if(k<1.5h) {
                    a=1-smoothstep(.23h,.94h,r2);
                } else if(k<2.5h) {
                    a=(1-y)*(1-y);
                } else if(k<3.5h) {
                    a=1-smoothstep(.30h,1.h,y);
                } else if(k<4.5h) {
                    a=saturate(1-r2);
                    a*=a;
                } else if(k<5.5h) {
                    half edge=saturate((1-r2)*38);
                    a=(.055h+.24h*r2*r2+.87h*pow(saturate(r2),12.h))*edge;
                } else if(k<6.5h) {
                    a=saturate(1-abs(xy.x)-abs(xy.y));
                    a=1-(1-a)*(1-a)*(1-a);
                } else if(k<7.5h) {
                    a=1-smoothstep(.7h,1.h,abs(xy.x)+abs(xy.y));
                } else if(k<8.8h) {
                    // Layered tips move up each flame. Alpha holds a darker
                    // perimeter around the light centre, even in sunlight.
                    float t=_SunTime*9.1+saturate(k-8.0)*17.4;
                    half h=.5h+.5h*xy.y;
                    half curve=xy.x+h*(.28h*sin(t-h*6.1)+.15h*sin(t*1.97-h*11));
                    half ridge=abs(curve)+h*h*.82h+.083h*sin(xy.x*7+t-11*h);
                    a=(1-smoothstep(.49h,.98h,ridge))*smoothstep(0,.16h,h)*(1-smoothstep(.68h,1,h));
                    half heart=1-smoothstep(.18h,.66h,ridge+.29h*h);
                    i.tint.rgb=lerp(half3(1,.043h,.002h),half3(1,.49h,.032h),heart);
                    i.tint.rgb+=half3(.55h,.41h,.21h)*heart*heart;
                } else if(k<9.95h) {
                    // Irregular smoke edges with a very soft, cooler upper rim.
                    float seed=saturate(k-9.0)*25+_SunTime*1.12;
                    half r=r2+.14h*sin(xy.x*9+seed)*sin(xy.y*6-seed)+.11h*cos((xy.x-xy.y)*7-seed*1.8);
                    a=1-smoothstep(.004h,1.h,r);
                    i.tint.rgb*=.91h+.24h*xy.y;
                } else if(k<10.5h) {
                    half edge=1-smoothstep(.79h,1.h,r2);
                    half2 v=xy+half2(.29h,-.41h);
                    half gleam=1-smoothstep(.01h,.16h,dot(v,v));
                    a=edge*(.39h+.61h*r2+.43h*gleam);
                    i.tint.rgb*=.27h+.6h*r2+.43h*xy.y;
                    i.tint.rgb+=half3(.8h,.96h,.5h)*gleam;
                } else if(k<11.5h) {
                    // Waxy pad, veined from its cleft to the outer rim.
                    half thin=abs(xy.x-xy.y*.21h);
                    half cut=(1-smoothstep(.0h,.039h,thin-max(xy.y,0)*.19h))*smoothstep(-.09h,.24h,xy.y);
                    a=(1-smoothstep(.74h,.99h,r2))*(1-cut);
                    half vein=1-smoothstep(.0h,.05h,thin);
                    i.tint.rgb*=.89h+.49h*vein+.23h*xy.y+.14h*r2;
                } else if(k<12.95h) {
                    // Along-strip coordinates. Streams of condensed air taper
                    // independently at either edge of the circulating column.
                    float u=xy.x*26.0-saturate(k-12.0)*9.1;
                    float time=_SunTime*3.7+saturate(k-12.0)*11.0;
                    float v=xy.y+.163*sin(u*.85+time)+.106*sin(2.03*u-time);
                    float w=v+.073*sin(2.8*u+1.68*time);
                    float streaks=sin(v*9.0+u*.31-time)+.43*sin(26*w+u*.7+1.14*time);
                    float curl=.72+.21*sin(.81*u-time)+.157*sin(1.57*u+time);
                    a=(1-smoothstep(.26,.98,abs(v)))*(1-smoothstep(.78,1.0,y));
                    a*=saturate(curl+.19*streaks);
                    float edge=(1-smoothstep(.02,.38,abs(w-.36)))*smoothstep(-.28,.47,streaks);
                    i.tint.rgb*=.93+.19*streaks+.59*edge;
                    i.tint.rgb+=half3(.21,.24,.27)*edge;
                } else if(k<13.95h) {
                    // The two ends turn opposite ways. Dark blue at the far
                    // side of the opening keeps the rim legible on a beach.
                    float r=sqrt(r2);
                    float spin=(k>13.25h?-1:1)*_SunTime*3.91;
                    float angle=atan2(xy.y,xy.x+.00001);
                    float flow=angle+spin*.67+3.7*r;
                    float wisps=sin(5*flow-3.3*r)+.53*sin(11*flow+spin*1.1)+.34*sin(19*flow-r*4);
                    float swirl=saturate(.51*wisps+.13*sin(4*flow+spin*3)+.21);
                    float filaments=saturate(.47+.31*sin(79*r+wisps*1.7+3*spin)+.38*swirl);
                    float edge=abs(r-.811+.022*sin(angle*5+spin)+.017*wisps);
                    float hot=1-smoothstep(.002,.049,edge);
                    float cloud=saturate(1-edge*2.1);
                    a=(1-smoothstep(.805,.995,r))*saturate(.76+hot+.46*r2+.26*swirl);
                    half3 night=half3(.013,.004,.066)+r2*half3(.127,.008,.34);
                    i.tint.rgb=night+i.tint.rgb*cloud*cloud*(.35+filaments*1.12);
                    i.tint.rgb+=half3(.045,.31,.63)*swirl*r+half3(.68,.83,1)*hot;
                } else if(k<14.95h) {
                    // A curved, split pennon with a bright rachis and barbs.
                    float x=xy.x+.31*(1-xy.y*xy.y);
                    float sweep=xy.y-.24*abs(x);
                    float barbs=sin(28*sweep+.41*xy.y);
                    float gap=.27*smoothstep(.5,1,barbs)*smoothstep(.05,.53,abs(x));
                    float breadth=saturate(.71*(1-xy.y*xy.y)*(1+.39*xy.y));
                    float shaft=1-smoothstep(.006,.058,abs(x));
                    a=max(1-smoothstep(-.013,.073,abs(x)-breadth+gap),shaft);
                    a*=1-smoothstep(.85,1,y);
                    i.tint.rgb*=.71+.23*xy.y+.14*barbs+.18*sign(x);
                    i.tint.rgb+=half3(.92,.38,.049)*shaft;
                } else if(k<15.95h) {
                    // Soot and cooling fractures draped over the ground.
                    float flecks=Dust(xy*15+6.33);
                    float weather=Dust(xy*4.8+25.1);
                    float d=r2+.38*(weather-.5)+.18*(flecks-.5);
                    float core=1-smoothstep(.05,.381,d);
                    float2 c=xy*4.75+float2(flecks,weather)*.51;
                    float2 f=frac(c);
                    float first=12,second=12;
                    [unroll] for(int n=0;n<9;n++) {
                        float2 key=float2(n%3,n/3)-1;
                        float2 q=key+Mica(floor(c)+key)-f;
                        float l=dot(q,q);
                        second=min(second,max(l,first));
                        first=min(first,l);
                    }
                    float ripple=1-smoothstep(.015,.138,second-first);
                    float heat=saturate(k-15.0)*1.13;
                    a=(1-smoothstep(.142,.961,d))*(.81+.19*flecks);
                    i.tint.rgb=half3(.047,.024,.038)*(.59+1.13*flecks+.74*r2)
                              +i.tint.rgb*heat*((ripple+.45*core+.063)*(.55+weather));
                } else if(k>=21.h) {
                    // An advancing pressure front, then a thinner wake.
                    // Its radial coordinate is projected on the home terrain.
                    float dist=sqrt(r2);
                    float2 d=xy/max(.001,dist);
                    float n=Dust(d*14.7-_SunTime*1.71);
                    float f=Dust(d*38.+n+_SunTime*2.17);
                    float crest=dist+.018*(f-.4)+.043*(n-.18);
                    float rim=1-smoothstep(.016,.089,abs(crest-.948));
                    float wake=1-smoothstep(.014,.274+.16*n,abs(crest-.921));
                    float glint=1-smoothstep(.008,.027,abs(crest-.947));
                    float wisps=pow(saturate(.18+.4*n+.44*f),4.);
                    float sun=pow(saturate(abs(d.x*d.y*2.)-.012),14.);
                    sun+=pow(saturate(max(abs(d.x),abs(d.y))),41.);
                    a=(.68*rim+(.48+.71*wisps)*wake+.34*sun*dist)*(1-smoothstep(.904,1.,dist));
                    i.tint.rgb*=.46+.61*f+.38*n;
                    i.tint.rgb+=half3(.316,.297,.212)*rim+half3(.89,.786,.541)*glint;
                } else if(k>=20.h) {
                    // Short-lived turbulent jets from meteor craters.
                    // Dissolve all four edges as they rise out of the dust.
                    float h=.5+.5*xy.y;
                    float2 q=xy*float2(2.48,1.93)+float2((k-20)*23,-_SunTime*4);
                    float n=Dust(q);
                    float f=Dust(q*2.83-n*1.71);
                    float thrum=h*(n-.54)+.22*(f-.5);
                    float spine=abs(xy.x+.45*thrum);
                    float cone=spine+.52*h*h+thrum*.73;
                    float hot=1-smoothstep(.12,.7,cone+.25*h);
                    a=(1-smoothstep(.36,.96,cone))*(1-smoothstep(.68,.99,abs(xy.x)));
                    a*=smoothstep(.02,.33,h)*(1-smoothstep(.5,1.,h));
                    i.tint.rgb=lerp(half3(.27,.05,.037),half3(1.35,.22,.012),saturate(.94+n-h));
                    i.tint.rgb+=hot*half3(.41,.57,.17)*(.42+f);
                } else if(k>=19.h) {
                    // A rotating crust over a bright core. The leading
                    // edge heats first and cracks open between the plates.
                    float v=sqrt(saturate(1-r2));
                    float2 q=xy*(1.5-.52*v)+float2(k*5,_SunTime*2.25);
                    float n=Dust(q*2.2), f=Dust(q*6.7+n);
                    float d=r2+.227*(n-.57)+.09*(f-.49);
                    float edge=smoothstep(.34,.91,d);
                    float split=abs(n*.8+.27*f-.52);
                    float lava=1-smoothstep(.011,.073,split);
                    float hot=saturate(.97*lava+edge+.64*saturate(-xy.y-.17));
                    i.tint.rgb=half3(.071,.029,.036)*(.57+n+.54*f)
                               +half3(.71,.055,.003)*f*f
                               +half3(1.34,.144,.01)*hot+half3(.51,.84,.36)*pow(hot,4.);
                    a=1-smoothstep(.78,1.,d);
                } else if(k>=18.h) {
                    // Smoke and windblown embers along the changing outer
                    // edge of a shower. Always fall off within its radius.
                    float t=_SunTime*.81;
                    float dist=sqrt(r2);
                    float2 q=xy*8.3-float2(1.,.41)*t;
                    float n=Dust(q);
                    float f=Dust(q*3.27+float2(n,-.36*t));
                    float d=dist+.066*(n-.57)+.038*(f-.48);
                    float lip=1-smoothstep(.006,.095,abs(d-.941));
                    float fire=lip*(.27+n)*(.24+.92*f);
                    float veil=.09+.34*n*n+.09*f;
                    float interior=smoothstep(.14,.96,d);
                    a=(veil*(.58+interior)+.73*fire)*(1-smoothstep(.943,1.,dist));
                    i.tint.rgb=lerp(half3(.075,.027,.039),half3(.51,.109,.023),interior*.65)
                               +fire*half3(1.33,.26,.027)+half3(.47,.57,.28)*fire*fire;
                } else if(k>=16.99h) {
                    // Length and signed width on the continuous plume.
                    // Convection moves towards the tip as the muzzle banks.
                    float t=_SunTime;
                    float along=xy.x;
                    float2 p=float2(along*5.8-t*5.6,xy.y*2.44+along*.41);
                    float n=Dust(p);
                    float fine=Dust(p*2.35+float2(-t*3.2,n));
                    float swirl=.29*sin(11*along-5.12*t)*along;
                    float w=abs(xy.y+swirl+.26*(n-.5)+.13*(fine-.5));
                    float d=w+.32*along+(.8*n+.29*fine-.55)*(.22+.53*along);
                    float main=1-smoothstep(.37,.81,d);
                    float core=1-smoothstep(.008,.53,d);
                    float fade=1-smoothstep(.68,1.,along+.19*(n-.51));
                    a=main*fade*(1-smoothstep(.75,1.,y));
                    i.tint.rgb=lerp(half3(.91,.029,.003),half3(1.33,.276,.014),main);
                    i.tint.rgb+=core*half3(.67,.78,.214)+core*core*half3(.41,.34,.36);
                } else {
                    // Curved facets shimmer near the rim, then briefly catch
                    // light across the whole shield on a real deflection.
                    float r=saturate(r2);
                    float z=sqrt(1-r);
                    float2 n=xy*(1.26-.3*z);
                    float when=_SunTime*.51;
                    n+=float2(.062*sin(when+n.y*3),.14*when);
                    float2 tile=float2(n.x*5.6,n.y*3.8);
                    tile.x+=.5*(floor(tile.y)-floor(tile.y*.5)*2);
                    float2 d=frac(tile)-.5;
                    float plate=max(abs(d.x),abs(d.y+.185*cos(5.4*d.x)));
                    float ridge=1-smoothstep(.013,.074,abs(plate-.426));
                    float flash=saturate(saturate(k-16.0)*1.2);
                    float edge=1-smoothstep(.934,1,r2);
                    float rim=pow(r,3.6);
                    float spark=saturate(xy.y*.82-xy.x*.41+.3);
                    float gleam=pow(saturate(dot(float3(xy,z),float3(-.443,.709,.55))),95);
                    float ray=saturate(1-abs(frac(n.y*.49+when*.72+.15*n.x)-.63)*8);
                    a=(.053+.23*rim+.74*smoothstep(.84,.98,r)+.17*flash)*edge;
                    a+=(ridge*(.179*rim+.062*ray+.32*flash)+.019*ray)*edge;
                    a+=gleam*.41*edge;
                    i.tint.rgb*=.48+.68*rim+.46*spark;
                    i.tint.rgb+=half3(.71,.89,1)*(gleam+.62*ridge*flash+.38*rim*spark);
                }
                a*=i.tint.a;
                return half4(i.tint.rgb*a, saturate(a*i.uv.w));
            }
            ENDHLSL
        }
    }
}
