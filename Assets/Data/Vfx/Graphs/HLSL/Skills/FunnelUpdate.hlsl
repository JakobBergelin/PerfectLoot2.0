#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Turns round the effect's centre and climbs, following it as it moves; sized and colored in its element
void FunnelUpdate(inout VFXAttributes attributes, in float3 origin, in float groundY, in float element, in float deltaTime)
{
    float turn = 7.0 * deltaTime;
    float2 o = attributes.targetPosition.xz;
    attributes.targetPosition.xz = float2(o.x * cos(turn) - o.y * sin(turn), o.x * sin(turn) + o.y * cos(turn));
    attributes.targetPosition.y += 0.5 * deltaTime;
    attributes.position = float3(origin.x, groundY, origin.z) + attributes.targetPosition;
    float3 still = float3(0.0, 0.0, 0.0), here = attributes.position;
    float2 s = ElementMove(element, attributes.age, attributes.lifetime, deltaTime, VFXRAND3 - 0.5, attributes.particleId * 0.618, here, still, attributes.angleZ);
    attributes.scaleX = s.x; attributes.scaleY = s.y;
    attributes.color = ElementBand(element, ElementLife(attributes.age, attributes.lifetime));
}
