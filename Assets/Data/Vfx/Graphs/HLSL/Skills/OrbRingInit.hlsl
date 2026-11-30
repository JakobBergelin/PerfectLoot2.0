#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// A spinning ring at the hit radius around the orb, its offset kept in targetPosition so it follows the orb (OrbitUpdate)
void OrbRingInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float element)
{
    float a = VFXRAND * 6.2831853;
    float r = max(radius, 0.2) * (0.92 + VFXRAND * 0.08);
    attributes.targetPosition = float3(cos(a) * r, (VFXRAND - 0.5) * 0.35, sin(a) * r);
    attributes.position = origin + attributes.targetPosition;
    attributes.lifetime = 0.3 + VFXRAND * 0.15;
    attributes.size = 0.16 + max(radius, 0.2) * 0.05;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
