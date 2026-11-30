#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// The orb's heart: a tight cluster at the effect's centre
void OrbCoreInit(inout VFXAttributes attributes, in float3 origin, in float element)
{
    attributes.targetPosition = (VFXRAND3 - 0.5) * 0.55;
    attributes.position = origin + attributes.targetPosition;
    attributes.lifetime = 0.25 + VFXRAND * 0.15;
    attributes.size = 0.35 + VFXRAND * 0.2;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
