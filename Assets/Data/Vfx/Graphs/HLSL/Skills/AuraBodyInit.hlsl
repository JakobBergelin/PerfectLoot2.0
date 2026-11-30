#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// The element licking up the unit's body (origin: its root, the capsule's centre)
void AuraBodyInit(inout VFXAttributes attributes, in float3 origin, in float element)
{
    attributes.position = origin + (VFXRAND3 - 0.5) * float3(0.8, 1.7, 0.8);
    attributes.velocity = float3(0.0, 0.4, 0.0);
    attributes.lifetime = 0.35 + VFXRAND * 0.2;
    attributes.size = 0.3 + VFXRAND * 0.2;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
