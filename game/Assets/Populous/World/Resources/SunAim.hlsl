#ifndef SUNCREST_AIM_INCLUDED
#define SUNCREST_AIM_INCLUDED
float4 _SunAim;

half3 SpellArea(half3 surface,float2 ground,float2 grid)
{
    float t=_SunAim.w;
    float2 fromCaster=WrappedOffset(ground,_CastReach.xy);
    float reach=length(fromCaster)-_CastReach.z;
    float px=clamp(length(fwidth(ground))*.7,.004,.17);
    float reachStroke=1-smoothstep(.011,.014+px*1.5,abs(reach));
    half3 deep=DisplayInk(half3(.11,.08,.09));
    half3 ivory=DisplayInk(half3(1,.91,.64));
    float gleam=sin(atan2(fromCaster.y,fromCaster.x+.00001)*14+t*1.4);
    surface=lerp(surface,deep,.63*(1-smoothstep(.02,.03+px*3,abs(reach))));
    surface=lerp(surface,ivory,reachStroke*(.73+.14*gleam));
    if(_SunAim.z==0 || _SunAim.y==4)return surface;

    bool cellMask=(_SunAim.y==1 || _SunAim.y==3);
    float2 centre=cellMask?floor(_CastAim.xy+.5):_CastAim.xy;
    float2 q=WrappedOffset(ground,centre);
    float2 d=abs(q);
    float radius=_SunAim.x;
    float edge=length(q)-radius;
    if(_SunAim.y==1 || _SunAim.y==2)edge=max(d.x,d.y)-radius;
    if(_SunAim.y==3)edge=max(max(d.x,d.y)-radius,(d.x+d.y-5)*.707);
    float polar=atan2(q.y,q.x+.00001);
    bool close=_SunAim.z>0;
    half3 ink=close?ivory:DisplayInk(_SunAim.z==-1?half3(1,.66,.21):half3(1,.28,.18));
    float glow=exp2(-abs(edge)*5.3);
    float fill=1-smoothstep(-px,px,edge);
    float wave=sin(t*3-length(q)*3)*.5+.5;
    float tick=smoothstep(.85,1,cos(polar*8));
    float visible=close?1:lerp(.15,1,smoothstep(-.15,.15,sin(polar*24+t*1.2)));
    surface=lerp(surface,deep,fill*.16);
    surface=lerp(surface,ink,fill*(.075+.038*wave)+glow*.19);
    surface=lerp(surface,deep,.82*(1-smoothstep(.036,.05+px*2.45,abs(edge))));
    surface=lerp(surface,ink,visible*(1-smoothstep(.014,.024+px*1.22,abs(edge))));
    if(radius>=1)
        surface=lerp(surface,ink,tick*(1-smoothstep(.04,.15,abs(edge)))*.88);
    if(_CastAim.w>0)
    {
        float strength=SAMPLE_TEXTURE2D(_BridgeFootprint,sampler_BridgeFootprint,(grid+.5)/_CastReach.w).r;
        float aa=max(.016,fwidth(strength));
        float waterline=1-smoothstep(.0,.04+aa*1.6,abs(strength-.5));
        float2 v=WrappedOffset(_CastAim.xy,_CastReach.xy);
        float along=dot(fromCaster,v)/max(.01,length(v));
        float flow=.5+.5*cos(along*5-t*4);
        surface=lerp(surface,DisplayInk(half3(.93,.79,.42)),(.16+.14*flow)*strength);
        surface=lerp(surface,ivory,.85*waterline);
    }
    return surface;
}
#endif
