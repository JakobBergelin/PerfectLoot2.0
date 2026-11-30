#ifndef PL_ELEMENT
#define PL_ELEMENT
// Skill effects in their element (art guide sections 4 and 13): every skill graph (SkillGraphBuilder) takes its
// Element from VfxInstance (a DamageType: 0 Cold, 1 Fire, 2 Physical, 3 Poison, 4 Lightning), which is the element its
// hits really deal, after item and skill conversions. The element picks the colors, hard bands along each particle's
// life from a bright core to a dark fringe, and how the particles move and look: fire rises and shrinks, cold hangs as
// diamonds and then shatters, poison drips and wobbles, lightning jitters and flickers, physical flies as thin steel
// streaks along the way it moves (stripes and lines, so it never reads as frost) that settle into brown dust.
// The helpers take plain values, never the particle's attributes: a graph only gives a block the attributes (and
// random numbers) its own function uses, so each block passes in what they need.

#define EL_COLD 0
#define EL_FIRE 1
#define EL_PHYSICAL 2
#define EL_POISON 3
#define EL_LIGHTNING 4

int ElementId(float element) { return (int)round(element); }

float ElementLife(float elapsed, float span) { return saturate(elapsed / max(span, 1e-4)); }

// t: 0 just born .. 1 dying. Linear colors (sRGB hex in the comments); the additive parts multiply them for glow
float3 ElementBand(float element, float t)
{
    int e = ElementId(element);
    float3 c0, c1, c2, c3;
    if (e == EL_FIRE)           { c0 = float3(1.0, 0.91, 0.72);  c1 = float3(1.0, 0.69, 0.14);  c2 = float3(1.0, 0.25, 0.024); c3 = float3(0.58, 0.034, 0.012); }  // #FFF6DC #FFD86A #FF8A2A #C8341C
    else if (e == EL_COLD)      { c0 = float3(0.89, 0.99, 1.0);  c1 = float3(0.52, 0.9, 1.0);   c2 = float3(0.21, 0.79, 1.0);  c3 = float3(0.04, 0.29, 0.58); }   // #F2FDFF #BFF3FF #7FE6FF #3A93C8
    else if (e == EL_POISON)    { c0 = float3(0.72, 1.0, 0.25);  c1 = float3(0.33, 1.0, 0.065); c2 = float3(0.06, 0.39, 0.027); c3 = float3(0.017, 0.12, 0.02); }  // #DDFF8A #9CFF4A #46A82E #24602A
    else if (e == EL_LIGHTNING) { c0 = float3(1.0, 1.0, 1.0);    c1 = float3(0.52, 0.69, 1.0);  c2 = float3(0.21, 0.39, 1.0);  c3 = float3(0.068, 0.2, 1.0); }    // #FFFFFF #BFD8FF #7FA8FF #4A7CFF
    else                        { c0 = float3(1.0, 1.0, 1.0);    c1 = float3(0.76, 0.8, 0.86);  c2 = float3(0.43, 0.25, 0.11); c3 = float3(0.155, 0.08, 0.04); }  // #FFFFFF #E2E8F0 steel, then #B08A5E #6E5038 brown dust
    return t < 0.18 ? c0 : t < 0.42 ? c1 : t < 0.72 ? c2 : c3;
}

// A particle's start in its element, on top of the effect's own: r1, r2 random 0..1. keep: false drops the particle (physical
// keeps about a third: its streaks read best when there are few)
void ElementInit(float element, float r1, float r2, inout float3 vel, inout float span, inout float spin, inout bool keep)
{
    int e = ElementId(element);
    if (e == EL_PHYSICAL && r2 > 0.35) keep = false;
    if (e == EL_FIRE) vel.y += 0.6 + r1 * 0.8;
    else if (e == EL_COLD) { vel *= 0.5; span *= 1.3; spin = 45.0 + (r2 > 0.5 ? 90.0 : 0.0); }    // Diamonds
    else if (e == EL_POISON) { vel *= 0.6; vel.y += 0.4; span *= 1.2; }
    else if (e == EL_LIGHTNING) { vel *= 1.6; span *= 0.6; }
    else vel.xz *= 1.3;
}

// Each frame: how it moves in its element. Returns its size at this point of its life, across and along (the
// particle's x and y scale), and may turn it (spin, degrees on screen). jitter: random -0.5..0.5 each frame; phase: a
// number that stays the same for the particle
float2 ElementMove(float element, float elapsed, float span, float dt, float3 jitter, float phase, inout float3 pos, inout float3 vel, inout float spin)
{
    int e = ElementId(element);
    float t = ElementLife(elapsed, span);
    if (e == EL_FIRE)
    {
        vel.y += 1.4 * dt;
        return 1.0 - t * t;
    }
    if (e == EL_COLD)
    {
        // Hangs still, then shatters away in the last fifth
        vel *= 1.0 - 3.0 * dt;
        vel.y -= 0.6 * dt;
        return t < 0.8 ? 1.0 : 1.0 - (t - 0.8) / 0.2;
    }
    if (e == EL_POISON)
    {
        // Drips, wobbling like a bubble
        vel.y -= 2.2 * dt;
        vel *= 1.0 - 1.5 * dt;
        return (1.0 - t) * (1.0 + 0.18 * sin(elapsed * 22.0 + phase));
    }
    if (e == EL_LIGHTNING)
    {
        // Jitters and flickers between bright and dim
        pos += jitter * 0.12;
        return (1.0 - t) * (frac(elapsed * 18.0 + phase) > 0.4 ? 1.0 : 0.55);
    }
    // Physical: a thin streak lying along the way it flies (turned on screen for the game camera, which looks down at
    // about 50 degrees: world z and y both point up the screen), then settling into a brown dust puff
    vel *= 1.0 - 4.0 * dt;
    if (t < 0.6)
    {
        float2 screen = float2(vel.x, vel.z * 0.77 + vel.y * 0.64);
        if (dot(screen, screen) > 1e-4) spin = degrees(atan2(screen.y, screen.x)) - 90.0;
        float fade = 1.0 - t / 0.6 * 0.5;
        return float2(0.2 * fade, 1.9 * fade);
    }
    float d = (t - 0.6) / 0.4;
    return (0.7 + 0.5 * d) * (1.0 - d * d);
}
#endif
