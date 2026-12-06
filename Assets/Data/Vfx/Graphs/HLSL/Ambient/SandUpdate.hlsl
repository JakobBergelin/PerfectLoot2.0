#include "Assets/Data/Vfx/Graphs/HLSL/Ambient/AmbientCommon.hlsl"

// Carried by the sea breeze in gusts, skipping a little up and down
void SandUpdate(inout VFXAttributes attributes)
{
    float t = attributes.age, p = attributes.texIndex;
    float gust = 0.6 + 0.4 * sin(t * 1.7 + p);
    attributes.velocity = float3(2.2, sin(t * 5.0 + p) * 0.15, 0.8) * gust;
    attributes.alpha = 0.7 * AmbientFade(attributes.age, attributes.lifetime, 0.3, 0.6);
}
