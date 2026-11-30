#include "Assets/Data/Vfx/Graphs/HLSL/Skills/Element.hlsl"

// A spinning column over the ground (groundY) that covers the hit radius: narrow at the foot, as wide as the radius
// higher up. Its offset from the effect's centre is kept in targetPosition (x, z sideways; y height above the ground),
// so it follows the moving effect exactly (FunnelUpdate)
void FunnelInit(inout VFXAttributes attributes, in float3 origin, in float radius, in float groundY, in float element)
{
    float h = 2.4 * pow(VFXRAND, 1.5);     // Crowded toward the foot, so it reads as a column from the camera above
    float a = VFXRAND * 6.2831853;
    float r = max(radius, 0.3) * (0.35 + 0.65 * saturate(h / 2.4)) * (0.85 + 0.15 * VFXRAND);
    attributes.targetPosition = float3(cos(a) * r, h, sin(a) * r);
    attributes.position = float3(origin.x, groundY, origin.z) + attributes.targetPosition;
    attributes.lifetime = 0.45 + VFXRAND * 0.25;
    attributes.size = 0.2 + max(radius, 0.3) * 0.05 + VFXRAND * 0.1;
    attributes.angleZ = VFXRAND * 360.0;
    ElementInit(element, VFXRAND, VFXRAND, attributes.velocity, attributes.lifetime, attributes.angleZ, attributes.alive);
}
