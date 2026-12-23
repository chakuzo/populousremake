#ifndef SUN_MEADOW_INCLUDED
#define SUN_MEADOW_INCLUDED

TEXTURE2D(_Eclipse);
SAMPLER(sampler_Eclipse);
TEXTURE2D(_Solstice);
SAMPLER(sampler_Solstice);
TEXTURE2D(_SunMeadow);
SAMPLER(sampler_SunMeadow);
TEXTURE2D(_Hills);
TEXTURE2D(_SunCoast);
SAMPLER(sampler_SunCoast);
float _TideBlend;
TEXTURE2D(_Roots);
TEXTURE2D(_Footings);
SAMPLER(sampler_Footings);

half3 DisplayInk(half3 c)
{
    #ifndef UNITY_COLORSPACE_GAMMA
    return SRGBToLinear(max(c,0));
    #else
    return c;
    #endif
}

// Each painted material occupies a quarter of the sheet. Reflect inside
// its border rather than allowing adjacent colours into the mip chain.
half3 Gouache(float2 p,float2 tile)
{
    float2 q=abs(frac(p*.5)*2-1);
    float2 uv=tile*.5+.012+q*.476;
    half3 tint=SAMPLE_TEXTURE2D_GRAD(_SunMeadow,sampler_SunMeadow,uv,ddx(p)*.476,ddy(p)*.476).rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
    tint=LinearToSRGB(tint);
    #endif
    return tint;
}

float InkBand(float d,float w,float aa)
{
    return 1-smoothstep(w-aa,w+aa,abs(d));
}

half3 TempleFloor(half3 base,float2 p,half3 paving,float noise,float grain,float width)
{
    // One circular clearing per active tribe. Distance and azimuth stay wrapped so the
    // setting survives a camera pan across longitude zero.
    float best=100;
    float2 delta=0;
    int tribe=0;
    [unroll] for(int i=0;i<8;i++)
    {
        float2 from=WrappedOffset(p,_Courts[i].xy);
        float dd=dot(from,from);
        if(dd<best && _Courts[i].z>0)
        {
            best=dd;delta=from;tribe=(int)_Courts[i].w;
        }
    }
    float2 dx=ddx(p)*.218,dy=ddy(p)*.218;
    if(best>15.2)return base;
    float r=sqrt(best);
    float2 st=delta*.218+float2(.499,.507);
    half4 mosaic=SAMPLE_TEXTURE2D_GRAD(_Solstice,sampler_Solstice,saturate(st),dx,dy);
    #ifndef UNITY_COLORSPACE_GAMMA
        mosaic.rgb=LinearToSRGB(mosaic.rgb);
    #endif
    half3 enamel=tribe==0?half3(.07,.41,.78):tribe==1?half3(.84,.22,.059):
        tribe==2?half3(1,.73,.03):tribe==3?half3(.067,.63,.285):
        tribe==4?half3(.62,.19,.84):tribe==5?half3(.99,.45,.04):
        tribe==6?half3(.03,.76,.72):half3(.98,.90,.79);
    // Radial flagstones. Perturb the edges in world space, so a pan or a
    // change in zoom cannot slide the mortar across the rock.
    float aa=max(.008,width*.58);
    float grit=.37*(grain-.46)+.33*(noise-.5)+.3*(paving.g-.43);
    float bed=r+.24*grit;
    float row=step(1.42,bed)+step(2.142,bed);
    float count=10+row*5;
    float angle=atan2(delta.y,delta.x+.00001)*.159154943;
    float bearing=angle*count+.216+.357*row+.23*grit;
    float cell=frac(floor(bearing)/count);
    half salt=frac(52.982*frac(cell*5.31+.426*row));
    float joint=min(abs(bed-1.42),min(abs(bed-2.142),abs(bed-3.036)));
    joint=min(joint,abs(frac(bearing+.5)-.5)*6.283*r/count+.71*max(0,.883-r));
    half3 slab=lerp(half3(.609,.524,.43),paving*half3(1.18,1.205,1.237),.46);
    slab*=.91+.216*salt+.49*grit;
    float bevel=InkBand(joint-.049,.018,aa);
    slab+=bevel*.058;
    slab*=1-.62*InkBand(joint,.019,aa);
    half tint=smoothstep(.016,.19,mosaic.b-mosaic.r);
    half3 medallion=lerp(mosaic.rgb*half3(.824,.859,.865),(.52+1.06*mosaic.b)*enamel,tint);
    float brass=max(1-smoothstep(.779,.808,r),
        (1-smoothstep(1.02,1.073,r))*smoothstep(.204,.31,mosaic.r-mosaic.b));
    slab=lerp(slab,medallion*(.95+.4*grit),brass);
    // Individual studs only between the sun rays, flush with the paving.
    float mark=length(float2((frac(angle*8)-.5)*.843,r-1.095));
    slab=lerp(slab,half3(.324,.213,.133),1-smoothstep(.078-aa,.078+aa,mark));
    slab=lerp(slab,half3(.913,.681,.357),1-smoothstep(.061-aa,.061+aa,mark));
    float border=r+.63*grit;
    half3 ink=lerp(base,base*half3(.778,.639,.543)+.231*paving,.815*(1-smoothstep(3.06,3.856,border)));
    ink*=1-.42*InkBand(border-3.048,.072,aa+.066);
    return lerp(ink,slab,1-smoothstep(3.013-aa,3.095+aa,bed+.044*(salt-.5)));
}

// A wave of obsidian runs out from the spell centre while the earth
// rises. Project in world space so the metal rim follows the crater.
half3 EclipseFloor(half3 original,float2 p,half3 rock,float grain,float detail,float width,out half3 emission)
{
    emission=0;
    float age=_FinalBattle.z;
    float2 q=WrappedOffset(p,_FinalBattle.xy);
    float r=length(q);
    float noise=.44*(grain-.5)+.69*(detail-.5);
    float front=smoothstep(55,126,age)*11;
    float arrival=smoothstep(-.54,.43,front-r-noise);
    float edge=1-smoothstep(8.42,10.94,r+noise);
    float2 scale=float2(.0802,.0785);
    float2 uv=saturate(q*scale+float2(.5,.512));
    half3 stone=SAMPLE_TEXTURE2D_GRAD(_Eclipse,sampler_Eclipse,uv,ddx(p)*scale,ddy(p)*scale).rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
        stone=LinearToSRGB(stone);
    #endif
    // Cool ash in the basin and hot seams on the broken outer wall.
    float rim=smoothstep(6.08,6.49,r+.33*noise);
    float pulse=.55+.44*sin(age*.109+r*2.41+grain*5);
    float heat=smoothstep(5.9,6.65,r)*(1-smoothstep(7.6,8.8,r));
    float crack=InkBand(grain+.28*detail-.59,.018,.026+width);
    float fissure=crack*heat*smoothstep(.35,.69,detail+.2*grain);
    half3 rimInk=rock*half3(.61,.52,.62)*(.83+.21*detail);
    half3 tile=stone*half3(.99,1.03,1.08)*(.94+.13*grain);
    tile=lerp(tile,rimInk,rim);
    float originalFire=smoothstep(.52,.78,stone.r-stone.g)*smoothstep(6.05,6.56,r)*(1-rim);
    float rimLava=.09*heat+(fissure*.94+originalFire)*(.81+.27*pulse);
    float movingLine=InkBand(front-r-noise,.081,.18)*smoothstep(54,69,age)*(1-smoothstep(117,132,age));
    float lit=1-smoothstep(0,12,abs(_FinalBattle.w));
    float gold=InkBand(r-1.02,.037,.041)+.73*InkBand(r-4.17,.029,.03);
    emission=half3(1,.27,.035)*(movingLine*.95+rimLava*arrival)
        +half3(1,.58,.11)*gold*(.078+.071*pulse+.71*lit)*arrival;
    return lerp(original,tile,arrival*edge);
}

half3 Ocean(Varyings i,float coast,float width,float wake,float cloud,half3 sand,half3 stone)
{
    float2 p=i.grid;
    float time=_WaterTime*(6.2831853/256);
    float2 warp=p*float2(.25,.5);
    float swell=GroundNoise(warp+float2(7,5)*time*5.092958,32u,width*.45);
    float eddy=GroundNoise(p*.75+float2(-3,4)*time*5.092958+swell*1.42,32u,width*.7);
    float drift=sin(dot(p,float2(.0981748,1.423534))+eddy+time*51);
    float shoal=coast+.4*(swell-.5)+.18*(eddy-.5)+.04*drift;
    half3 deep=lerp(half3(.112,.193,.256),half3(.233,.335,.411),saturate(.85*swell+.33*cloud));
    half3 teal=lerp(half3(.149,.335,.397),half3(.298,.521,.541),smoothstep(-3.7,-.4,shoal));
    half3 sea=lerp(deep,teal,smoothstep(-6.7,-.9,shoal));
    sea=lerp(sea,half3(.61,.828,.733),smoothstep(-1.17,.43,shoal)*.78);
    // Wind pushes differently over the shoals and in the open channel.
    // Bend the overlapping wave trains in a low-frequency current so the
    // glints do not form an obvious stripe at tactical camera heights.
    float2 shear=float2(.51*cloud+.62*eddy,.54*swell-.23*eddy);
    float2 lineUV=float2(p.x-p.y,p.x+p.y)+shear;
    float ripple=sin(dot(p,float2(3.0434,9.42478))+4*swell+3*eddy-92*time);
    float spark=sin(dot(lineUV,float2(6.28318,9.42478))+6*eddy+54*time);
    float second=sin(dot(lineUV,float2(1.5708,-8.63938))+5*swell+75*time);
    float fine=GroundNoise(float2(p.x*4,p.y*8)+float2(.19*spark+eddy,.21*ripple+.8*drift),256u,width*6);
    float fineVisibility=1-smoothstep(.045,.21,width);
    float shimmer=smoothstep(.48,.84,fine)*fineVisibility;
    // Two interlocking wave fields move on the island's 256 second clock.
    // The lattice wraps in space and time. Keep the caustics on the bed
    // while the wind ripples above them drift towards the beach.
    float2 row=float2(p.x+p.y,p.y-p.x);
    float curl=GroundNoise(row*float2(2,6)+float2(.58*spark+1.5*eddy,.74*ripple+1.95*swell+time*10.185916),64u,width*7);
    float fold=GroundNoise(p*float2(8,16)+float2(.62*second+curl*1.87,.68*spark+time*20.371832),128u,width*12);
    float capillary=(.45*curl+.38*fine+.44*fold-.635)*fineVisibility;
    float2 nudge=.047*float2(spark-second,ripple+second)+.018*float2(spark,ripple)*fineVisibility;
    nudge+=.163*float2(capillary,(curl-.53)*fineVisibility);
    float2 bend=2*_Curvature*(i.positionWS.xz-_WorldFocus.xy);
    float3 n=normalize(float3(nudge.x+bend.x,1,nudge.y+bend.y));
    float3 look=GetWorldSpaceNormalizeViewDir(i.positionWS);
    float rim=pow(1-saturate(dot(look,n)),2.8);
    float spec=pow(saturate(dot(n,normalize(_MainLightPosition.xyz+look))),39);
    float broad=saturate(.54+.25*drift+.21*ripple+.16*second+.24*(swell-.5));
    float depth=smoothstep(-4.2,-.54,shoal);
    float rippleNet=abs(.26*ripple+.21*second+.17*spark+fine+.35*curl-.72);
    float glint=1-smoothstep(.014,.063+.57*width,rippleNet);
    float window=smoothstep(.32,.71,.52*cloud+.37*eddy+.21*swell);
    float waterlight=.19*broad+.129*eddy+.38*capillary;
    sea*=.836+waterlight+.091*(cloud-.4);
    // The same sand and basalt continue underneath the shallows.
    // Leave darker submerged patches in the lee of a headland.
    float pool=GroundNoise(p*2+.15*float2(eddy,ripple),256u,width*2);
    float reef=smoothstep(.654,.834,.68*pool+.29*cloud+.16*stone.b);
    half3 bed=lerp(sand*half3(.79,.938,.946),stone*half3(.35,.66,.745),reef);
    float shorelight=smoothstep(-2.75,.18,shoal);
    half3 inland=lerp(bed*half3(.57,.871,.985),bed,smoothstep(-1.4,.06,shoal));
    sea=lerp(sea,inland,shorelight*(.27+.31*window+.46*reef));
    sea+=half3(.184,.217,.183)*glint*depth*(.32+window)*fineVisibility;
    sea=lerp(sea,half3(.75,.88,.95),rim*.56);
    float fleck=smoothstep(.721,.906,.44*fold+.37*fine+.20*curl+.129*broad);
    sea+=half3(.89,.97,.91)*(.52*spec*(.17+shimmer)+.064*shimmer*smoothstep(.62,.93,broad)+.321*fleck*fineVisibility);

    // A narrow leading edge curls over. Isolated strings of bubbles
    // linger behind it, thinning to open water between successive waves.
    float phase=coast+.061*ripple+.161*(eddy-.5)-.094*drift+.105*capillary;
    float wave=sin(56*time+4*eddy+1.33*swell);
    float crest=phase+.172+.133*wave;
    float thickness=lerp(.035,.143,shimmer)*(.81+.33*curl);
    float skin=InkBand(crest,thickness,max(.019,width*.79));
    float lace=abs(.53*fold+.27*curl+.30*fine-.56);
    float strand=1-smoothstep(.017,.059+width*.46,lace);
    float bubbles=smoothstep(.414,.78,.44*curl+.5*fold+.13*fine);
    float band=InkBand(crest+.19,.14,.173+width);
    float foam=skin*(.26+.43*bubbles+.425*strand);
    foam+=band*(.16+.49*strand+.36*bubbles)*smoothstep(.25,.67,fine);
    float runnel=InkBand(phase+.75+.23*sin(41*time+3*eddy),.05,.135+width);
    foam+=runnel*(.22+.63*strand+.44*bubbles)*smoothstep(.35,.71,eddy);
    float froth=smoothstep(.32,.77,fine+.24*eddy-.07*drift);
    float swash=InkBand(coast+.033,.057,.086+width*.67);
    float churn=smoothstep(.48,.84,.55*fine+.38*eddy+.27*curl);
    foam+=froth*swash*(.16+.45*strand)+(.18+.47*churn)*wake;
    return lerp(sea,half3(.949,.988,.989),saturate(foam)*.97);
}

#include "SunBasalt.hlsl"
#include "SunMarsh.hlsl"

half3 PaintCoast(Varyings i,float width,float breakage,out float wet)
{
    float2 p=i.grid;
    float2 vertexUV=(p+.5)/_WorldFocus.z;
    float4 shore=SAMPLE_TEXTURE2D(_SunCoast,sampler_SunCoast,vertexUV);
    float coverage=SAMPLE_TEXTURE2D(_Hills,sampler_SunCoast,vertexUV).a;
    float coast=(lerp(shore.g,shore.b,_TideBlend)*255-128)/18;
    float terrain=i.ground.w;
    float patch=GroundNoise(p*.5,64u,width*.5);
    float gust=GroundNoise(p*.125,16u,width*.125);
    float sun=GroundNoise(p*.0625+float2(1.32,1.18),8u,width*.0625);
    float detail=GroundNoise(p*2+patch*2,256u,width*2);
    coast+=(1+1.75*shore.a)*(.17*(detail-.5)+.32*(patch-.5));
    // Steep profiles cross the water plane well before their cell centre.
    // Do not extend the foam up the cliff just because a wet cell touches it.
    float steep=smoothstep(.012,.067,terrain)*(1-shore.a*(1-smoothstep(.16,.35,terrain)));
    coast=lerp(coast,max(coast,(terrain-.074)*3.2),steep);
    wet=1-smoothstep(-.045,.105,coast);
    float3 n=normalize(i.ground.xyz);
    float2 bend=2*_Curvature*(i.positionWS.xz-_WorldFocus.xy);
    float3 normal=normalize(float3(n.x+bend.x*n.y,n.y,n.z+bend.y*n.y));
    float2 drift=float2(gust,patch)*.30+detail*.026;
    float2 diagonal=float2(p.x+p.y,p.y-p.x);
    half3 grass=Gouache(p*.1875+drift,float2(0,1));
    half3 fine=Gouache(diagonal*.25+drift,float2(0,1));
    half3 dust=Gouache(diagonal*.125-.22*drift,float2(1,1));
    half3 rock=Gouache(p*.25-.4*drift,float2(0,0));
    half3 sand=Gouache(p*.1875+drift*.32,float2(1,0));
    // The grass atlas has a lower middle value than the former painted field.
    // Keep its dry tips and scuffed patches at both camera distances.
    float brush=.58*grass.g+.42*fine.g-.393;
    float mixMeadow=.49*gust+.24*patch+.31*sun+.54*brush;
    half3 fern=lerp(half3(.171,.203,.146),half3(.335,.358,.202),smoothstep(.13,.52,mixMeadow));
    half3 young=lerp(half3(.454,.437,.231),half3(.68,.592,.385),smoothstep(.41,.88,mixMeadow));
    half3 field=lerp(fern,young,smoothstep(.32,.76,mixMeadow));
    field*=.971+1.18*brush+.075*detail;
    field=lerp(field,grass*half3(1.016,1.028,1.037),.34);
    half3 soil=lerp(dust,dust*half3(.943,1.025,1.107),.87)+.034*sand;
    float track=(.36*detail+.18*patch+.46*gust)-brush*.45;
    float exposed=smoothstep(.512,.789,track)*.926;
    float bare=max(exposed,i.raisedSoil*.94);
    field=lerp(field,soil*half3(1.033,1.049,1.076),bare);
    float slope=1-n.y+detail*.046;
    // Retain flecks of soil between stones without shifting the tree line.
    float cliffs=coverage+coverage*(1-coverage)*(.91*(detail-.5)+.6*(patch-.5));
    // Slope projection keeps a cliff face detailed even if one tile
    // climbs two metres. Fractures cross strata and pick up cool shadows.
    float2 cliffUV=float2(.05,-.47)*terrain+drift*.37;
    half3 westRock=Gouache(cliffUV+float2(p.y*.3125,.015625*p.x),float2(0,0));
    half3 northRock=Gouache(cliffUV+float2(p.x*.3125,.015625*p.y),float2(0,0));
    half3 fissures=lerp(northRock,westRock,smoothstep(-.16,.16,abs(n.x)-abs(n.z)));
    if(cliffs>.001)
    {
        float2 slab=float2(.75*p.x+.25*p.y,.25*p.x-.75*p.y);
        slab+=float2(.14,.47)*terrain+.26*float2(patch,detail);
        float rockLight=RockPlate(slab,width*1.03,patch);
        float ridge=sin(terrain*13+gust*6+patch*7+detail*2);
        float seam=1-smoothstep(-1,-.62,ridge);
        half3 oxide=lerp(half3(.789,.865,1.063),half3(1.037,.973,.99),smoothstep(.16,.72,patch));
        rock=lerp(rock,fissures,smoothstep(.06,.28,slope));
        rock*=oxide*(1.02-.081*seam+.153*(detail-.5))*rockLight;
        half lichen=(1-smoothstep(.122,.31,slope))*smoothstep(.41,.68,gust+.41*(detail-.5)+.18*brush);
        rock=lerp(rock,rock*half3(.72,.91,.57),lichen*(1-.88*coverage));
        rock*=lerp(half3(.48,.62,.73),half3(1,1,1),smoothstep(.051,.328,terrain+.11*(detail-.48)));
    }
    float beach=smoothstep(.025,.29,terrain+.13*(patch-.55)+.075*brush);
    beach*=smoothstep(.21,1.32,coast+.29*(gust-.3));
    sand*=lerp(half3(.63,.67,.66),half3(.99,.99,.95),smoothstep(-.15,.54,coast));
    sand*=lerp(half3(1,1,1),half3(.59,.66,.74),shore.a*.86);
    // A darker wet margin remains visible outside the moving white water.
    float margin=smoothstep(.025,.38,coast+.094*(detail-.5)+.052*(patch-.5));
    sand*=lerp(half3(.84,.872,.91),half3(1,1,1),margin);
    field=lerp(sand,field,beach);
    field=lerp(field,rock,cliffs);
    float2 stepMark=SAMPLE_TEXTURE2D(_Footings,sampler_Footings,i.positionWS.xz/_WorldFocus.z).rg;
    float worn=smoothstep(.022,.561,stepMark.y+brush*.36+.146*(detail-.5));
    // Light, dusty edges and a little exposed gravel where feet repeatedly land.
    half3 path=lerp(soil*half3(1.053,1.101,1.147),sand*half3(.93,.904,.911),.188);
    path*=1+.21*(dust.g-.42)-.135*smoothstep(.49,.735,stepMark.y)*(1-smoothstep(.78,.94,stepMark.y));
    field=lerp(field,path,worn*(.989-.65*cliffs));
    field=TempleFloor(field,i.positionWS.xz,rock,detail,dust.g,width);
    half3 eclipseLight=0;
    if(_FinalBattle.z>52)
        field=EclipseFloor(field,i.positionWS.xz,rock,dust.g,detail,width,eclipseLight);
    half light=saturate(.136+dot(normal,normalize(half3(-.732,.646,-.408))));
    half3 shade=lerp(half3(.52,.627,.758),half3(1.146,1.109,.964),light);
    field*=shade*(.88+.18*sun+.102*gust);
    if(_HasFaults!=0 && wet<.999)
    {
        half3 mask=SAMPLE_TEXTURE2D_LOD(_FaultMask,sampler_FaultMask,p/_WorldFocus.z,0).rgb;
        if(mask.b>.006)field=Basalt(field,p,width,rock,shade.g,mask);
    }
    if(_HasPools!=0 && wet<.999)field=Mire(field,p,width);
    half roots=SAMPLE_TEXTURE2D(_Roots,sampler_Footings,(i.positionWS.xz+.5)/_WorldFocus.z).r;
    float3 viewDelta=i.positionWS-GetCameraPositionWS();
    roots*=lerp(.96,.59,smoothstep(30,362,dot(viewDelta,viewDelta)));
    field*=lerp(half3(1,1,1),half3(.297,.408,.545),roots*(1-stepMark.x));
    field*=lerp(half3(1,1,1),half3(.29,.359,.481),stepMark.x);
    half3 sea=wet>.001 ? Ocean(i,coast,width,breakage,sun,sand,rock):0;
    half3 ink=lerp(field,sea,wet);
    return DisplayInk(ink*Daylight(i.positionWS,i.pos)+ReflectedFire(i.positionWS,normal,ink)+eclipseLight);
}
#endif
