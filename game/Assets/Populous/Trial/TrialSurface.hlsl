// The depth and colour passes must agree on the foliage outlines. Keep the
// centre clear when the player orbits through a tree near the waterline.
CBUFFER_START(UnityPerMaterial)
    float _Mode;
CBUFFER_END
float _StudyTime, _StudyDistance, _StudySpan;

float3 GardenPosition(float3 world, half alpha)
{
    if (_Mode<.5 && alpha<.4)
        world.x+=.054*sin(.68*_StudyTime+world.z*.94+world.x*.73)*saturate(1-2.5*alpha);
    return world;
}

void GardenCutaway(float3 world)
{
    if (_Mode>=-.5) return;
    float3 v=TransformWorldToView(world);
    if (-v.z>=_StudyDistance-.65) return;
    // At the wider eight-person framing the lens is behind the ring of
    // palms. Remove the near grove as a whole, never a slice of a trunk.
    if (_StudySpan>3) discard;
    float2 xy=v.xy*_StudyDistance/max(.05,-v.z);
    // Only clear objects in front of the model silhouettes. Keep the near
    // shore in the overhead view, including peripheral palms and shrubs.
    float2 offset=float2(max(0,abs(xy.x)-_StudySpan),xy.y);
    if (dot(offset,offset)<2.4) discard;
}
