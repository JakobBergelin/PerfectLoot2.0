#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

void SwipeStreakUpdate(inout VFXAttributes attributes, in float element)
{
    float t = ElementLife(attributes.age, attributes.lifetime);
    attributes.scaleX = 1.0 - t; attributes.scaleY = 1.0 - t;
    attributes.color = ElementBand(element, t * 0.6) * 2.0;
}
