#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Sparks thrown off the blade, sideways out of its band
void SwipeSparkInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float3 forward, in float element)
{
    float3 along = normalize(float3(forward.x, 0.0, forward.z) + float3(1e-4, 0.0, 0.0));
    float3 across = float3(along.z, 0.0, -along.x);
    float side = VFXRAND * 2.0 - 1.0;
    float r = max(radius, 0.2);
    attributes.position = origin + across * side * r;
    attributes.velocity = across * sign(side) * (1.5 + VFXRAND * 2.0) + float3(0.0, 1.0 + VFXRAND, 0.0) + along * VFXRAND;
    attributes.lifetime = 0.3 + VFXRAND * 0.2;
    attributes.size = 0.1 + VFXRAND * 0.06;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
