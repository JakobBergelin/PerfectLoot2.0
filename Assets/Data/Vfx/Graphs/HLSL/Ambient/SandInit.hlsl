#include "Assets/Data/Vfx/Graphs/HLSL/Ambient/AmbientCommon.hlsl"

// Sand blown along the open beach, low over the ground (not in the groves or out at sea)
void SandInit(inout VFXAttributes attributes, in float3 boundsCenter, in float3 boundsSize, in VFXSampler2D forest,
              in float4x4 forestMatrix, in VFXSampler2D ground, in float4x4 groundMatrix, in float3 color)
{
    float3 best = 0;
    float bestForest = 2;
    for (int i = 0; i < 3; i++)
    {
        float3 spot = AmbientSpot(boundsCenter, boundsSize, VFXRAND2);
        float f = AmbientForest(forest, forestMatrix, spot);
        if (f < bestForest) { best = spot; bestForest = f; }
    }
    attributes.alive = bestForest < 0.3;
    best.y = AmbientGround(ground, groundMatrix, best) + 0.05 + VFXRAND * 0.45;
    attributes.position = best;
    attributes.lifetime = 1.5 + VFXRAND * 1.5;
    attributes.size = 0.03 + VFXRAND * 0.03;
    attributes.color = color;
    attributes.texIndex = VFXRAND * 100.0;
}
