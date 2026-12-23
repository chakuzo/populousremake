#ifndef SUN_BASALT_INCLUDED
#define SUN_BASALT_INCLUDED

// An irregular crust floating on the liquid. The two nearest cells supply
// the depth of a fissure. A different tone per fragment breaks the tiling.
float3 CinderPlate(float2 p)
{
    int2 origin=int2(floor(p));
    float2 f=frac(p);
    float best=8,other=8,tint=0;
    [unroll] for(int y=-1;y<=1;y++)
    [unroll] for(int x=-1;x<=1;x++)
    {
        uint2 tile=(uint2)MapCell(origin+int2(x,y));
        uint seed=tile.x*0x9e3779b9u+tile.y*0x85ebca6bu+0x42f2de81u;
        seed^=seed>>16;
        seed*=0x7feb352du;
        seed^=seed>>15;
        float2 c=float2(seed&255u,(seed>>8)&255u)*(1./255.);
        float2 d=float2(x,y)+.112+.776*c-f;
        float v=dot(d,d);
        other=min(other,max(best,v));
        if(v<best){best=v;tint=c.y;}
    }
    return float3(other-best,tint,best);
}

half3 Basalt(half3 field,float2 p,float width,half3 rock,half brightness,float3 mask)
{
    float heat=lerp(mask.x,mask.y,_TideBlend);
    float crackle=GroundNoise(p*12,256u,width*12);
    float grain=GroundNoise(p*23,128u,width*23);
    float block=GroundNoise(p*1.5,64u,width*1.5);
    float scorch=smoothstep(.07,.77,mask.z+.33*(block-.5)+.18*(crackle-.5));
    float2 q=float2(p.x+p.y,p.x-p.y);
    float soot=GroundNoise(q*3+block,128u,width*4.24);
    // Burnt land is still unbuildable. Let the footprints and the old
    // paving show through patches of ash after the last cracks darken.
    half3 ash=half3(.138,.103,.137)+rock*half3(.35,.267,.245);
    ash*=.67+.41*soot+.42*block+.35*(grain-.5)+.5*(crackle-.5);
    float2 lift=float2(GroundNoise(q*8,128u,width*11),grain);
    float2 overhang=float2(soot,crackle)*.205+float2(block,.73*soot)*.72+lift*.123;
    float3 oldPlate=CinderPlate(1.5*q+overhang);
    float sharp=1-smoothstep(.06,.29,width);
    float oldSeam=smoothstep(.016,.109+width,oldPlate.x);
    ash*=brightness*(1+sharp*(.23*(oldPlate.y-.45)+.32*(oldSeam-.85)));
    float exposed=.77+.16*block+.064*grain;
    half3 result=lerp(field,ash,scorch*exposed);
    if(heat<.012)return result;

    // The animation wraps in 256 seconds.
    float cycle=_WaterTime*(6.2831853/256);
    float2 curl=float2(sin(34*cycle+block*5),cos(27*cycle+2*soot));
    float drift=GroundNoise(p*.75+.28*curl,32u,width*.84);
    float billow=GroundNoise(q*1.5+drift*.7+curl*.3,128u,width*2.5);
    float2 offset=overhang+.64*float2(drift,billow)+.115*curl;
    float3 cells=CinderPlate(q*1.5+offset);
    float aa=clamp(1.95*width,.018,.23);
    float joint=cells.x+.13*(grain-.5)+.073*(crackle-.5);
    float opening=saturate(.91*drift+.53*billow+.29*block-.39);
    float seams=1-smoothstep(.009,.067+.145*opening+aa,joint);
    float heart=1-smoothstep(.004,.011+.069*opening+aa,joint);
    float fresh=1-smoothstep(.012,.063+aa,oldPlate.x);
    seams=lerp(seams,max(.71*fresh,seams),smoothstep(.21,.62,heat));
    float molten=.245*block+.55*drift+.44*billow+.14*crackle+.12*cells.y-.18;
    float flood=smoothstep(.476,.81,molten+.23*(crackle-.5));
    float coast=saturate(heat*1.44-.34+.32*(soot-.5));
    float burn=saturate(1.19*heat-.37);
    float flow=(.30+.72*burn)*flood;
    float seamHeat=seams*(.24+.86*burn)*(.43+.97*opening);
    float ridge=saturate((1-flow)*seamHeat+flow);
    float melt=coast*smoothstep(.083,.51,ridge+.10*(grain-.5));
    float core=coast*saturate(.10+.7*ridge+.24*heart+.19*(billow-.5)+.21*(grain-.5));
    float hot=pow(saturate(core),3);
    float rim=1-smoothstep(.104,.375+aa,joint);
    half3 crust=ash*half3(.64,.53,.63)*(.54+.74*cells.y)+half3(.39,.058,.014)*rim*(.2+.8*coast);
    crust+=half3(.18,.006,.0)*flood*burn;
    half3 iron=lerp(half3(.50,.042,.006),half3(1.09,.23,.009),smoothstep(.14,.7,core));
    iron+=half3(.37,.61,.125)*hot;
    iron+=half3(.094,.162,.205)*hot*hot*hot;
    half3 lava=lerp(crust,iron,melt);
    return lerp(result,lava,smoothstep(.02,.38,heat+(.18*soot+.08*crackle-.13)));
}
#endif
