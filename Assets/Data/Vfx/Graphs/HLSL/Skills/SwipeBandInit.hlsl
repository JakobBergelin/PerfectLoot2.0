#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Swipe's blade band: puffs across the hit circle's width (size: its radius), sideways to the way it sweeps (forward),
// so the trail they leave covers exactly what the swing hits
void SwipeBandInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float3 forward, in float element)
{
    float3 along = normalize(float3(forward.x, 0.0, forward.z) + float3(1e-4, 0.0, 0.0));
    float3 across = float3(along.z, 0.0, -along.x);
    float r = max(radius, 0.2);
    attributes.position = origin + across * (VFXRAND * 2.0 - 1.0) * r * 0.95 + float3(0.0, (VFXRAND - 0.5) * 0.3, 0.0);
    attributes.velocity = -along * (0.4 + VFXRAND * 0.6);
    attributes.lifetime = 0.2 + VFXRAND * 0.12;
    attributes.size = 0.18 + r * 0.22;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
    // Physical: the crescent ribbons alone carry it (SwipeStreakInit)
    if (ElementId(element) == EL_PHYSICAL) attributes.alive = false;
}
