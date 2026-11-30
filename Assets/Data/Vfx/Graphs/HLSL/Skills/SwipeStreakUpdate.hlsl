#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// Tapers away from its newest end and fades from the element's bright core toward its second band (never its dark fringe)
void SwipeStreakUpdate(inout VFXAttributes attributes, in float element)
{
    float t = ElementLife(attributes.age, attributes.lifetime);
    float s = pow(1.0 - t, 1.6);
    attributes.scaleX = s; attributes.scaleY = s;
    attributes.color = ElementBand(element, t * 0.4) * (1.6 * (1.0 - t * 0.6));
}
