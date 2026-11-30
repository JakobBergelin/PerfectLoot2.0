#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

void AuraRingUpdate(inout VFXAttributes attributes, in float element)
{
    float t = ElementLife(attributes.age, attributes.lifetime);
    attributes.scaleX = 1.0 - t * t; attributes.scaleY = 1.0 - t * t;
    attributes.color = ElementBand(element, 0.3) * 2.5;
}
