#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Alpha-clipped puffs in their element's colors and motion
void SkillUpdate(inout VFXAttributes attributes, in float element, in float deltaTime)
{
    float2 s = ElementMove(element, attributes.age, attributes.lifetime, deltaTime, VFXRAND3 - 0.5, attributes.particleId * 0.618, attributes.position, attributes.velocity, attributes.angleZ);
    attributes.scaleX = s.x; attributes.scaleY = s.y;
    attributes.color = ElementBand(element, ElementLife(attributes.age, attributes.lifetime)) * 1.0;
}
