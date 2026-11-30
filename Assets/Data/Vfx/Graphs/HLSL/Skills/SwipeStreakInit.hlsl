#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Swipe's cutting line: a ribbon through the hit circle's path (origin, the circle's centre), as wide as the circle
void SwipeStreakInit(inout VFXAttributes attributes, in float3 origin, in float radius)
{
    attributes.position = origin;
    attributes.lifetime = 0.22;
    attributes.size = max(radius, 0.2) * 0.7;
}
