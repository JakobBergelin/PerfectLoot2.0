#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// A ring of dots racing out over the ground (groundY) from the hit's centre, reaching its radius as they die
void ShockRingInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float groundY)
{
    float a = VFXRAND * 6.2831853;
    float3 dir = float3(cos(a), 0.0, sin(a));
    attributes.lifetime = 0.28;
    attributes.position = float3(origin.x, groundY + 0.08, origin.z) + dir * 0.2;
    attributes.velocity = dir * (max(radius, 0.3) - 0.2) / 0.28;
    attributes.size = 0.16 + radius * 0.02;
}
