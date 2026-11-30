#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// The blade's main crescent: a wide ribbon through the hit circle's path (origin: the circle's centre) that tapers as it
// fades, so the swing leaves one clean swoosh as wide as most of what it hits
void SwipeStreakInit(inout VFXAttributes attributes, in float3 origin, in float radius)
{
    attributes.position = origin;
    attributes.lifetime = 0.3;
    attributes.size = max(radius, 0.2) * 1.15;
}
