#ifndef ISLAND_SUN_MATERIALS
#define ISLAND_SUN_MATERIALS

// The whole part of the painted swatch is a finish, the rest is in
// bind space. The same material response is used on the deck portrait.
// An untagged, textured costume uses a subdued general-purpose finish.
struct Garment
{
    half skin, metal, stone, feather, hair, cloth, eye;
    float2 brush;
};
Garment ClothAndMetal(float2 uv,half painted)
{
    Garment g;
    float id=painted>.5 ? floor(uv.x) : 0;
    g.skin=id==2;
    g.metal=id==3 ? 1 : id==8 ? .68 : 0;
    g.stone=id==4;
    g.hair=id==5;
    g.feather=id==6;
    g.eye=id==7;
    g.cloth=id==1;
    g.brush=float2(frac(uv.x)-.5,uv.y);
    return g;
}

half3 HandPaint(half3 ink,Garment g)
{
    float2 p=g.brush;
    // Drop the finer strokes as they get smaller than a pixel. They are
    // painted onto the costume and never slide across the skin as it turns.
    float measure=max(fwidth(p.x),fwidth(p.y));
    float coarse=1-smoothstep(.007,.03,measure);
    float fine=1-smoothstep(.002,.008,measure);
    float wave=sin(368*p.x+22*p.y+1.3*sin(p.y*87));
    float brush=cos(137*p.x-291*p.y+.79*wave);
    float thread=cos(773*p.y+15*brush);
    half streak=(wave*.035+brush*.033)*coarse;
    ink*=1+streak*(g.metal+.39*g.cloth)+.021*thread*fine*g.cloth;
    ink*=1+(.03*wave+.043*cos(801*p.x+5*sin(19*p.y)))*fine*g.hair;
    float plume=length(p*float2(1.429,1));
    ink*=1+g.feather*fine*.036*cos(784*plume+1.3*wave);
    return ink;
}

half3 SurfaceLight(Garment g,half3 ink,half3 c,half3 n,half3 eye,half3 key,half light)
{
    half nv=saturate(dot(n,eye));
    half nl=dot(n,key);
    half edge=1-nv;
    half3 reflection=reflect(-eye,n);
    half gloss=saturate(dot(n,normalize(eye+key)));
    half sky=smoothstep(-.22,.62,reflection.y);
    half warm=smoothstep(.04,.84,reflection.x);
    half band=smoothstep(.58,.91,1-abs(reflection.y+.31*reflection.x-.17));
    half3 sun=half3(1,.83,.49);
    half3 sea=half3(.32,.68,1);
    half3 glint=lerp(sea,sun,warm);
    half shine=gloss*gloss;
    shine*=shine;shine*=shine;shine*=shine;
    half sharp=shine*shine*shine;
    c+=half3(.062,.069,.075)*shine*light;
    // Satin and feather edges pick up the colour of the sky.
    c+=g.cloth*ink*(.27*edge*edge+.08*sky);
    c+=g.feather*half3(1,.89,.72)*(.077*sky+.12*edge+.08*shine);
    c+=g.hair*half3(.47,.51,.68)*(.155*band+.119*shine)*light;
    // A warm half-tone across the terminator keeps faces legible in shade.
    half halfTone=1-abs(clamp(nl*1.36-.05,-1,1));
    c+=g.skin*(ink*half3(.16,.092,.064)*halfTone+half3(.073,.029,.013)*edge+
               half3(.149,.117,.094)*shine*light);
    c+=g.eye*(half3(.33,.48,.73)*sharp+.053*ink)*light;
    // Broad gold reflections carry at game distance. Reserve sharp
    // highlights and the cool lower facet for the polished stone.
    half reflected=.64+.36*light;
    half3 gold=c*(.88+.16*sky+.13*warm)+.15*band*(ink+sun*.32);
    gold+=glint*(.13*edge+.09*sky)+sun*(.135*shine+.37*sharp)*light;
    c=lerp(c,gold,g.metal*reflected);
    half inner=pow(saturate(-reflection.y),3);
    half3 jewel=c*.95+half3(.021,.18,.145)*(inner+.53*sky+.59*band)+
                half3(.31,.94,.95)*(.18*edge+.46*sharp*light);
    return lerp(c,jewel,g.stone);
}
#endif
