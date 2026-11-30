#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// A hard ring of dots on the level's ground (groundY) at the hit radius around the effect's centre
void GroundRingInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float groundY)
{
    float a = VFXRAND * 6.2831853;
    attributes.position = float3(origin.x + cos(a) * radius, groundY + 0.06, origin.z + sin(a) * radius);
    attributes.lifetime = 0.25 + VFXRAND * 0.1;
    attributes.size = 0.13 + radius * 0.012;
}
