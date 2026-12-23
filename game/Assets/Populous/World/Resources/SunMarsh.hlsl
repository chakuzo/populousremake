#ifndef SUN_MARSH_INCLUDED
#define SUN_MARSH_INCLUDED

TEXTURE2D(_Wetland);
SAMPLER(sampler_Wetland);
int _HasPools;

// Acid green joins on a dark, reflective mire. Preserve the outline at
// strategy scale and the shape of each reed patch in a close view.
half3 Mire(half3 field,float2 p,float width)
{
    float4 map=SAMPLE_TEXTURE2D_LOD(_Wetland,sampler_Wetland,p/_WorldFocus.z,0);
    if(map.b+map.a<.001)return field;
    float2 centre=frac(p)-.5+(round(map.rg*255)-2);
    float time=_WaterTime*(6.2831853/256);
    float life=lerp(map.b,map.a,_TideBlend);
    float2 q=float2(p.x+p.y,p.x-p.y);
    float current=GroundNoise(q*1.5,128u,width*2.1);
    float scale=GroundNoise(p*5,128u,width*5);
    float2 flow=float2(sin(time*36+current*4),cos(time*29+scale*.7));
    float streak=GroundNoise(p*3+.22*flow+scale*.29,128u,width*3.1);
    float small=GroundNoise(q*10+current+.38*flow,128u,width*14.5);
    float2 d=abs(centre);
    float dist=max(d.x,d.y)*.88+length(centre)*.12;
    float shore=dist-1.52*life+.206*(current-.5)+.182*(scale-.5)+.107*(small-.5);
    float margin=1-smoothstep(-.25,.23,shore);
    if(margin<=.001)return field;
    half3 peat=half3(.117,.142,.112)*(.68+.45*scale+.32*small);
    float ripple=sin((279*6.2831853/128)*dot(p,float2(1,-1))+streak*12+31*time);
    float oil=smoothstep(.20,.76,.46*current+.54*streak+.12*ripple);
    half3 water=lerp(half3(.037,.072,.088),half3(.128,.303,.219),oil);
    float wisp=sin(streak*12.56+2*scale+small*1.27);
    float lace=smoothstep(.81,1,wisp)*smoothstep(.28,.71,scale+.07*ripple);
    water+=half3(.236,.401,.153)*(lace*.71+smoothstep(.72,.88,small)*.57);
    water+=half3(.021,.068,.045)*ripple*oil;
    float bank=smoothstep(-.52,-.06,shore);
    float moss=smoothstep(.45,.72,.64*current+.49*small+.12*streak);
    half3 reeds=lerp(peat,half3(.39,.469,.098)*(.77+.46*small),moss);
    half3 mire=lerp(water,reeds,bank);
    mire+=half3(.482,.703,.126)*InkBand(shore+.24,.014,.05+width)*(.37+.63*streak);
    return lerp(field,mire,margin);
}
#endif
