#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// A thin line along the inner edge of the hit circle's path, beside the main crescent
void SwipeInnerEdgeInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float3 forward)
{
    float3 along = normalize(float3(forward.x, 0.0, forward.z) + float3(1e-4, 0.0, 0.0));
    float3 across = float3(along.z, 0.0, -along.x);
    attributes.position = origin + across * (-1.0) * max(radius, 0.2) * 0.95;
    attributes.lifetime = 0.24;
    attributes.size = 0.04 + max(radius, 0.2) * 0.07;
}
