#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Additive sparks and motes: the element's colors, brightened so bloom catches them
void SkillGlowUpdate(inout VFXAttributes attributes, in float element, in float deltaTime)
{
    float2 s = ElementMove(element, attributes.age, attributes.lifetime, deltaTime, VFXRAND3 - 0.5, attributes.particleId * 0.618, attributes.position, attributes.velocity, attributes.angleZ);
    attributes.scaleX = s.x; attributes.scaleY = s.y;
    attributes.color = ElementBand(element, ElementLife(attributes.age, attributes.lifetime)) * 3.0;
}
