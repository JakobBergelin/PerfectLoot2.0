#include "Assets/Data/Vfx/Graphs/HLSL/Ambient/AmbientCommon.hlsl"

// Sun glints on the water: somewhere around a water corner, on its surface (surface: meters from the corner's height)
void GlintInit(inout VFXAttributes attributes, in StructuredBuffer<float4> water, in uint waterCount, in float surface, in float3 color)
{
    uint i = min((uint)(VFXRAND * waterCount), waterCount - 1);
    attributes.alive = waterCount > 0;
    attributes.position = water[i * 2].xyz + float3((VFXRAND - 0.5) * 4.0, surface + 0.03, (VFXRAND - 0.5) * 4.0);
    attributes.lifetime = 0.5 + VFXRAND * 0.6;
    attributes.size = 0.1 + VFXRAND * 0.12;
    attributes.color = color;
}
