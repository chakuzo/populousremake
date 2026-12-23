Shader "Hidden/Island/SunCompass"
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
            #pragma fragment Chart
            #include "UnityCG.cginc"

            #include "SunHills.hlsl"
            sampler2D _Coast;
            float4 _Origin; // world centre, span, reciprocal width
            float4 _Axes;   // right and north on the chart
            float4 _Basin;  // centre of curvature, local ground plane, bend
            float4 _Frame;  // vertical limits in NDC, width of dial and resolution
            float4x4 _Survey;
            float4 _Watch; // eye and fraction of the screen covered by the sidebar

            float3 Relief(float2 tile)
            {
                // Vertex indices are half a cell to the right and above a
                // ground point. Texel centres are another half step along.
                float2 uv=(tile+1)*_Origin.w;
                float coast=(tex2D(_Coast,uv).r*255-128)/18;
                float3 land=Hillside(tex2D(_Hills,uv),coast,0);
                float3 sea=lerp(float3(.03,.145,.24),float3(.062,.63,.66),exp2(min(0,coast)*.745));
                float scale=_Origin.z/_Frame.z;
                float interval=abs(frac(.455*(coast+.65)+.5)-.5);
                sea+=.077*(1-smoothstep(.0,.32*scale,interval))*smoothstep(-6.6,-.6,coast);
                float3 col=lerp(sea,land,smoothstep(-.45*scale,.45*scale,coast));
                col+=float3(.44,.39,.33)*(1-smoothstep(0,.78*scale,abs(coast+.07)));
                return col;
            }

            // Signed ground distance to a camera plane. Differentiate the
            // curved ground analytically. Screen derivatives of x/w jump
            // across the eye plane and at chart seams, drawing a second arc.
            float PlaneDistance(float4 plane,float4 ground,float2 slope)
            {
                float2 gradient=plane.xz-plane.y*slope;
                return dot(plane,ground)*rsqrt(max(1e-8,dot(gradient,gradient)));
            }

            float3 Sight(float3 base,float2 tile)
            {
                float2 d=tile-_Basin.xy;
                d-=round(d*_Origin.w)/_Origin.w;
                float k=_Basin.w;
                float2 xz=_Basin.xy+d;
                float4 ground=float4(xz.x,_Basin.z-dot(d,d)*k,xz.y,1);
                float2 slope=2*k*d;
                float4 w=_Survey[3];
                float side=min(PlaneDistance((1-2*_Watch.w)*w+_Survey[0],ground,slope),
                               PlaneDistance(w-_Survey[0],ground,slope));
                float up=min(PlaneDistance(_Survey[1]-w*_Frame.x,ground,slope),
                             PlaneDistance(w*_Frame.y-_Survey[1],ground,slope));
                // The locus of tangencies to the curved ground is a circle
                // centred under the eye. The far intersection is occluded.
                float2 offset=_Watch.xz-_Basin.xy;
                float radius=sqrt(max(0,dot(offset,offset)+(_Watch.y-_Basin.z)/max(k,1e-6)));
                float horizon=radius-length(_Watch.xz-xz);
                float depth=min(min(side,up),horizon)*(_Frame.z/_Origin.z);
                if(dot(w,ground)<=.01)return base;
                base+=.068*smoothstep(-.3,.3,depth);
                base*=.55+.45*smoothstep(.38,1.54,abs(depth));
                return lerp(base,float3(.99,.965,.865),1-smoothstep(.19,.84,abs(depth)));
            }
            half4 Chart(v2f_img i):SV_Target
            {
                float2 p=i.uv-.5;
                float2 tile=_Origin.xy+_Origin.z*(p.x*_Axes.xy+p.y*_Axes.zw);
                float r=length(p);
                float3 map=Relief(tile)*lerp(1,.45,smoothstep(.385,.48,r));
                map=Sight(map,tile);
                return half4(saturate(map),1-smoothstep(.485,.497,r));
            }
            ENDCG
        }
    }
}
