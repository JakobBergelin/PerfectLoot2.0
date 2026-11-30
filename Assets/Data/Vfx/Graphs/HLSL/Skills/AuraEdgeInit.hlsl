#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// The aura's element rising off the ground just inside its edge
void AuraEdgeInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float element)
{
    float a = VFXRAND * 6.2831853;
    float r = radius * (0.88 + VFXRAND * 0.12);
    attributes.position = origin + float3(cos(a) * r, -0.9, sin(a) * r);
    attributes.velocity = float3(0.0, 0.5 + VFXRAND * 0.5, 0.0);
    attributes.lifetime = 0.4 + VFXRAND * 0.25;
    attributes.size = 0.35 + VFXRAND * 0.25;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
