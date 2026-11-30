#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// A hard ring of dots on the ground at the aura's radius (size), around its unit (origin: the unit's root, about a
// meter above its feet)
void AuraRingInit(inout VFXAttributes attributes, in float3 origin, in float radius)
{
    float a = VFXRAND * 6.2831853;
    attributes.position = origin + float3(cos(a) * radius, -0.95, sin(a) * radius);
    attributes.lifetime = 0.3 + VFXRAND * 0.1;
    attributes.size = 0.14 + radius * 0.012;
}
