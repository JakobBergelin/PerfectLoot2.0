#include "Assets/Data/Vfx/Graphs/HLSL/Ambient/AmbientCommon.hlsl"

// A quick twinkle: up and down once over its life
void GlintUpdate(inout VFXAttributes attributes)
{
    float s = sin(3.14159 * saturate(attributes.age / attributes.lifetime));
    attributes.alpha = s * s;
}
