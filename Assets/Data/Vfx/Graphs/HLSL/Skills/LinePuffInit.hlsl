#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// The element along a line hit (the generic StrikeThrust): its centre (origin) and half its length (radius) both ways along forward
void LinePuffInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float3 forward, in float element)
{
    float3 along = normalize(float3(forward.x, 0.0, forward.z) + float3(1e-4, 0.0, 0.0));
    float3 across = float3(along.z, 0.0, -along.x);
    attributes.position = origin + along * (VFXRAND * 2.0 - 1.0) * max(radius, 0.3) + float3(0.0, -0.45, 0.0);
    attributes.velocity = across * (VFXRAND * 2.0 - 1.0) * 1.5 + along * VFXRAND;
    attributes.lifetime = 0.25 + VFXRAND * 0.15;
    attributes.size = 0.2 + VFXRAND * 0.12;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
