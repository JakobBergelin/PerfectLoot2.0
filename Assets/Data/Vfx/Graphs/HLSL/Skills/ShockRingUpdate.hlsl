#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

void ShockRingUpdate(inout VFXAttributes attributes, in float element)
{
    float t = ElementLife(attributes.age, attributes.lifetime);
    float s = 1.0 - t * t * t;
    attributes.scaleX = s; attributes.scaleY = s;
    attributes.color = ElementBand(element, 0.25) * 2.5;
}
