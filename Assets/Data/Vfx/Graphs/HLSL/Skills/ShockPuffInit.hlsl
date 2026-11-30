#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// The element thrown up across the hit's whole area (radius) on the ground (groundY)
void ShockPuffInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float groundY, in float element)
{
    float a = VFXRAND * 6.2831853;
    float r = sqrt(VFXRAND) * max(radius, 0.3);
    float3 dir = float3(cos(a), 0.0, sin(a));
    attributes.position = float3(origin.x, groundY + 0.2, origin.z) + dir * r;
    attributes.velocity = dir * (0.5 + VFXRAND) + float3(0.0, 0.6 + VFXRAND, 0.0);
    attributes.lifetime = 0.3 + VFXRAND * 0.2;
    attributes.size = 0.25 + max(radius, 0.3) * 0.06;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
