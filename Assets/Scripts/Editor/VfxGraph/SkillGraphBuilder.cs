using UnityEditor;
using UnityEngine;
using UnityEditor.VFX;
using UnityEngine.VFX;
using static VfxGraphKit;

/// <summary>
/// Builds the skill effects' VFX graphs. Each takes the same inputs from VfxInstance: Origin (where the effect is),
/// Size (the real radius of what it shows, in meters: the hit area after the area of effect bonus), Forward (the way it
/// faces) and Element (the damage type its hits really deal, after conversions), so it always covers what the skill hits,
/// in its element's colors and particle style (HLSL/Skills/Element.hlsl). VfxBuilder puts them in the skills' prefabs.
/// - SwipeBlade.vfx: follows Swipe's moving hit circle; a wide crescent ribbon along its path that tapers as it fades, a
///   thin line along each edge, puffs across its width (not for physical: its crescent carries it) and a few sparks.
/// - ElementAura.vfx: a ring of dots on the ground at the aura's radius, the element rising inside its edge and off the
///   unit's body (Immolation).
/// - ElementFunnel.vfx: a spinning column over the ground as wide as the hit radius, with a ring of dots at its foot
///   (Tornado). Follows its moving entity exactly.
/// - ElementOrb.vfx: a core, a spinning ring at the hit radius and puffs left behind (Frozen Orb, Plague Arrow).
/// - ElementShock.vfx: a one-shot for a round hit: a ring racing out to its radius and the element thrown up across it
///   (the generic StrikeShock).
/// - ElementGround.vfx: a field on the ground: a ring of dots at its radius and the element rising across it (Meteor's
///   burning ground).
/// - ElementArc.vfx, ElementLine.vfx: one-shots for a cone or a line hit: the element along its arc or its length (the
///   generic StrikeSlash and StrikeThrust).
/// SwipeBlade also follows Whirlwind's hit circle round the spinning player.
/// Graphs that stand on the ground also take GroundY, the level's ground height.
/// </summary>
static class SkillGraphBuilder
{
    public const string SwipeBlade = Root + "/SwipeBlade.vfx", ElementAura = Root + "/ElementAura.vfx",
                        ElementFunnel = Root + "/ElementFunnel.vfx", ElementOrb = Root + "/ElementOrb.vfx",
                        ElementShock = Root + "/ElementShock.vfx", ElementGround = Root + "/ElementGround.vfx",
                        ElementArc = Root + "/ElementArc.vfx", ElementLine = Root + "/ElementLine.vfx";
    const string Hlsl = Root + "/HLSL/Skills";
    // Element values (the game's DamageType, which this editor-only assembly can't see)
    const float Cold = 0f, Fire = 1f, Physical = 2f, Lightning = 4f;

    [MenuItem("Tools/VFX/Build Skill Graphs")]
    public static void Build()
    {
        var puff = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/VFXG_Puff.png");
        var mote = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/VFXG_Mote.png");
        var dot = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/VFXG_Dot.png");

        // Swipe: follows the hit circle as it sweeps
        var (resource, graph) = New(SwipeBlade);
        var inputs = Inputs(graph, 0.8f, Physical);
        // The main crescent and a thin line along each edge of the path (ribbons through the particles in spawn order)
        foreach (var init in new[] { "SwipeStreakInit", "SwipeOuterEdgeInit", "SwipeInnerEdgeInit" })
        {
            var streak = Particles(graph, Hlsl, init, "SwipeStreakUpdate", 128, 420f, dot, additive: true, strip: true);
            Link(inputs, streak.InitBlock, streak.UpdateBlock);
        }
        var band = Particles(graph, Hlsl, "SwipeBandInit", "SkillUpdate", 192, 420f, puff, additive: false, alphaClip: true);
        Link(inputs, band.InitBlock, band.UpdateBlock);
        var sparks = Particles(graph, Hlsl, "SwipeSparkInit", "SkillGlowUpdate", 64, 70f, mote, additive: true);
        Link(inputs, sparks.InitBlock, sparks.UpdateBlock);
        Save(resource, SwipeBlade);

        // An element aura around a unit
        (resource, graph) = New(ElementAura);
        inputs = Inputs(graph, 4f, Fire);
        // Dense enough to read as a ring at large radii (about 300 dots alive)
        var ring = Particles(graph, Hlsl, "AuraRingInit", "AuraRingUpdate", 400, 900f, dot, additive: true);
        Link(inputs, ring.InitBlock, ring.UpdateBlock);
        var edge = Particles(graph, Hlsl, "AuraEdgeInit", "SkillUpdate", 192, 160f, puff, additive: false, alphaClip: true);
        Link(inputs, edge.InitBlock, edge.UpdateBlock);
        var body = Particles(graph, Hlsl, "AuraBodyInit", "SkillUpdate", 48, 45f, puff, additive: false, alphaClip: true);
        Link(inputs, body.InitBlock, body.UpdateBlock);
        Save(resource, ElementAura);

        // A funnel over the ground (Tornado)
        (resource, graph) = New(ElementFunnel);
        inputs = Inputs(graph, 2f, Lightning);
        var column = Particles(graph, Hlsl, "FunnelInit", "FunnelUpdate", 256, 320f, puff, additive: false, alphaClip: true);
        Link(inputs, column.InitBlock, column.UpdateBlock);
        var motes = Particles(graph, Hlsl, "FunnelInit", "FunnelUpdate", 96, 110f, mote, additive: true);
        Link(inputs, motes.InitBlock, motes.UpdateBlock);
        var foot = Particles(graph, Hlsl, "GroundRingInit", "AuraRingUpdate", 256, 600f, dot, additive: true);
        Link(inputs, foot.InitBlock, foot.UpdateBlock);
        Save(resource, ElementFunnel);

        // An orb with a ring at its hit radius (Frozen Orb, Plague Arrow)
        (resource, graph) = New(ElementOrb);
        inputs = Inputs(graph, 1.5f, Cold);
        var core = Particles(graph, Hlsl, "OrbCoreInit", "OrbitUpdate", 64, 140f, puff, additive: false, alphaClip: true);
        Link(inputs, core.InitBlock, core.UpdateBlock);
        var orbit = Particles(graph, Hlsl, "OrbRingInit", "OrbitUpdate", 192, 420f, puff, additive: false, alphaClip: true);
        Link(inputs, orbit.InitBlock, orbit.UpdateBlock);
        var glints = Particles(graph, Hlsl, "OrbRingInit", "OrbitUpdate", 96, 160f, mote, additive: true);
        Link(inputs, glints.InitBlock, glints.UpdateBlock);
        var trail = Particles(graph, Hlsl, "OrbTrailInit", "SkillUpdate", 128, 120f, puff, additive: false, alphaClip: true);
        Link(inputs, trail.InitBlock, trail.UpdateBlock);
        Save(resource, ElementOrb);

        // A round hit landing (the generic StrikeShock): a ring racing out to its radius, the element across its area
        (resource, graph) = New(ElementShock);
        inputs = Inputs(graph, 2.5f, Physical);
        var shock = Particles(graph, Hlsl, "ShockRingInit", "ShockRingUpdate", 160, 0f, dot, additive: true, burst: 150);
        Link(inputs, shock.InitBlock, shock.UpdateBlock);
        var thrown = Particles(graph, Hlsl, "ShockPuffInit", "SkillUpdate", 64, 0f, puff, additive: false, alphaClip: true, burst: 48);
        Link(inputs, thrown.InitBlock, thrown.UpdateBlock);
        Save(resource, ElementShock);

        // A field on the ground (Meteor's burning ground and other hazards): a ring at its radius, the element across it
        (resource, graph) = New(ElementGround);
        inputs = Inputs(graph, 3f, Fire);
        var edge2 = Particles(graph, Hlsl, "GroundRingInit", "AuraRingUpdate", 320, 700f, dot, additive: true);
        Link(inputs, edge2.InitBlock, edge2.UpdateBlock);
        var field = Particles(graph, Hlsl, "ShockPuffInit", "SkillUpdate", 128, 90f, puff, additive: false, alphaClip: true);
        Link(inputs, field.InitBlock, field.UpdateBlock);
        Save(resource, ElementGround);

        // Cone and line hits landing (the generic StrikeSlash and StrikeThrust): the element along the arc or the line
        foreach (var (path, init) in new[] { (ElementArc, "ArcPuffInit"), (ElementLine, "LinePuffInit") })
        {
            (resource, graph) = New(path);
            inputs = Inputs(graph, 2f, Physical);
            var puffs = Particles(graph, Hlsl, init, "SkillUpdate", 48, 0f, puff, additive: false, alphaClip: true, burst: 36);
            Link(inputs, puffs.InitBlock, puffs.UpdateBlock);
            Save(resource, path);
        }
        Debug.Log("Skill graphs built");
    }

    struct SkillInputs { public VFXParameter Origin, Size, Forward, Element, GroundY; public VFXGraph Graph; }

    // The inputs every skill graph has (VfxInstance sets them every frame); size and element are what the graph shows in the editor
    static SkillInputs Inputs(VFXGraph graph, float size, float element) => new SkillInputs
    {
        Graph = graph,
        Origin = Exposed(graph, "Origin", Vector3.zero),
        Size = Exposed(graph, "Size", size),
        Forward = Exposed(graph, "Forward", Vector3.forward),
        Element = Exposed(graph, "Element", element),
        GroundY = Exposed(graph, "GroundY", 0f),
    };

    // Links the inputs a block's HLSL function takes (by its parameter names), and the delta time
    static void Link(SkillInputs inputs, params UnityEditor.VFX.Block.CustomHLSL[] blocks)
    {
        foreach (var block in blocks)
        {
            if (block == null) continue;
            foreach (var slot in block.inputSlots)
            {
                var name = slot.name.TrimStart('_');
                var source = name switch { "origin" => inputs.Origin, "radius" => inputs.Size, "forward" => inputs.Forward, "element" => inputs.Element, "groundY" => inputs.GroundY, _ => null };
                if (source != null) source.outputSlots[0].Link(slot);
                else if (name == "deltaTime") DeltaTime(inputs.Graph, slot);
            }
        }
    }
}
