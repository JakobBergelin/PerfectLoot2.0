#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// The element along a cone hit's arc (the generic StrikeSlash): out to its radius, 70 degrees to each side of forward
void ArcPuffInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float3 forward, in float element)
{
    float3 along = normalize(float3(forward.x, 0.0, forward.z) + float3(1e-4, 0.0, 0.0));
    float a = radians((VFXRAND * 2.0 - 1.0) * 70.0);
    float3 dir = float3(along.x * cos(a) - along.z * sin(a), 0.0, along.x * sin(a) + along.z * cos(a));
    float r = max(radius, 0.3);
    attributes.position = origin + dir * r * (0.65 + VFXRAND * 0.35) + float3(0.0, -0.45, 0.0);
    attributes.velocity = dir * (1.0 + VFXRAND * 1.5);
    attributes.lifetime = 0.25 + VFXRAND * 0.15;
    attributes.size = 0.18 + r * 0.07;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
