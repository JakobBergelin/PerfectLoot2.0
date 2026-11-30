#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Puffs it leaves behind in the air as it flies, in its element's motion
void OrbTrailInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float element)
{
    attributes.position = origin + (VFXRAND3 - 0.5) * float3(1.0, 0.4, 1.0) * max(radius, 0.2) * 0.6;
    attributes.velocity = (VFXRAND3 - 0.5) * 0.6;
    attributes.lifetime = 0.4 + VFXRAND * 0.3;
    attributes.size = 0.25 + max(radius, 0.2) * 0.12;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
