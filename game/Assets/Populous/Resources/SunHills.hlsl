// Both map projections use the same altitude, slope and fraction of bare
// ground as the close view, in unbent world coordinates.
sampler2D _Hills;

float3 Hillside(float4 hill,float coast,float grain)
{
    float height=hill.r*1020;
    float2 gradient=(hill.gb*255-128)*(.00382*2);
    float3 normal=normalize(float3(-gradient.x,1,-gradient.y));
    float sun=dot(normal,normalize(float3(-.55,.72,.46)));
    float3 meadow=lerp(float3(.60,.675,.336),float3(.284,.448,.217),smoothstep(42,430,height));
    float3 stone=lerp(float3(.494,.398,.31),float3(.739,.689,.608),smoothstep(250,970,height));
    float3 shore=lerp(float3(.88,.736,.478),meadow,smoothstep(.2,1.32,coast)*smoothstep(8,86,height));
    float3 land=lerp(shore,stone,hill.a);
    return land*(.62+.56*sun+grain*.141);
}
