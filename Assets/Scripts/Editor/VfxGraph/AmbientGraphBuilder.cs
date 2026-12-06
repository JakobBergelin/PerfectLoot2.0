using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using static VfxGraphKit;

/// <summary>
/// Builds the biomes' ambient graphs (LevelAmbientGraph). Behavior in HLSL/Ambient (one file per function);
/// LevelAmbientGraphView sets the exposed level data. Colors follow the art guide.
/// Brightwater Hollow: fireflies in the forest, pollen over the clearings, leaves falling at the forest's edge, mist
/// drifting over the water and splashes where the rivers pass bridges and rocks. Fireflies are warm candle (a free accent,
/// kept pale so it isn't Summoner gold), leaves the forest kit's greens and a yellow, mist the biome's mist color.
/// Tidewrack Dunes: sand blowing along the open beach, sun glints twinkling on the shallows, specks of sea spray drifting
/// in the sunlight and a thin haze over the water.
/// </summary>
static class AmbientGraphBuilder
{
    public const string Path = Root + "/BrightwaterHollow_Ambient.vfx";
    public const string TidewrackPath = Root + "/TidewrackDunes_Ambient.vfx";
    const string Hlsl = Root + "/HLSL/Ambient";

    [MenuItem("Tools/VFX/Build Ambient Graphs")]
    public static void Build()
    {
        BuildBrightwater();
        BuildTidewrack();
    }

    // The level data LevelAmbientGraphView hands every graph
    class LevelInputs
    {
        public VFXParameter Center, Size, Forest, ForestMatrix, Ground, GroundMatrix, Water, WaterCount, Splashes, SplashCount;
        public (VFXParameter, VFXParameter) Bounds => (Center, Size);

        public LevelInputs(VFXGraph graph)
        {
            Center = Exposed(graph, "BoundsCenter", Vector3.zero);
            Size = Exposed(graph, "BoundsSize", Vector3.one * 100f);
            Forest = Exposed<Texture2D>(graph, "Forest", Texture2D.blackTexture);
            ForestMatrix = Exposed(graph, "ForestMatrix", Matrix4x4.identity);
            Ground = Exposed<Texture2D>(graph, "Ground", Texture2D.blackTexture);
            GroundMatrix = Exposed(graph, "GroundMatrix", Matrix4x4.identity);
            Water = Exposed<GraphicsBuffer>(graph, "Water", null);
            WaterCount = Exposed(graph, "WaterCount", 0u);
            Splashes = Exposed<GraphicsBuffer>(graph, "Splashes", null);
            SplashCount = Exposed(graph, "SplashCount", 0u);
        }

        // Bounds, forest mask and ground height into a block that spawns over the level (PollenInit and the like)
        public void Area(IVFXSlotContainer b)
        {
            Center.outputSlots[0].Link(Slot(b, "boundsCenter"));
            Size.outputSlots[0].Link(Slot(b, "boundsSize"));
            Forest.outputSlots[0].Link(Slot(b, "forest"));
            ForestMatrix.outputSlots[0].Link(Slot(b, "forestMatrix"));
            Ground.outputSlots[0].Link(Slot(b, "ground"));
            GroundMatrix.outputSlots[0].Link(Slot(b, "groundMatrix"));
        }

        // The water corners into a block that spawns on them (MistInit, GlintInit)
        public void OnWater(IVFXSlotContainer block)
        {
            Water.outputSlots[0].Link(Slot(block, "water"));
            WaterCount.outputSlots[0].Link(Slot(block, "waterCount"));
        }
    }

    static Texture2D Dot() => Sprite("VFXG_Dot", p => p.magnitude - 0.35f, glow: 0.9f);
    static Texture2D Mote() => Sprite("VFXG_Mote", p => p.magnitude - 0.8f);

    // A cartoon cloud puff: a few overlapping circles with a flat-ish bottom
    static Texture2D Puff() => Sprite("VFXG_Puff", p =>
    {
        float d = (p - new Vector2(0f, 0.05f)).magnitude - 0.48f;
        d = Mathf.Min(d, (p - new Vector2(-0.42f, -0.12f)).magnitude - 0.36f);
        d = Mathf.Min(d, (p - new Vector2(0.44f, -0.1f)).magnitude - 0.38f);
        d = Mathf.Min(d, (p - new Vector2(-0.12f, 0.38f)).magnitude - 0.3f);
        return Mathf.Max(d, -p.y - 0.42f);
    });

    static void BuildBrightwater()
    {
        var dot = Dot();
        var mote = Mote();
        // A leaf: two circles' overlap, pointed at both ends, with a short stem
        var leaf = Sprite("VFXG_Leaf", p =>
        {
            float body = Mathf.Max((p - new Vector2(0.55f, 0f)).magnitude, (p + new Vector2(0.55f, 0f)).magnitude) - 1.15f;
            float stem = Mathf.Max(Mathf.Abs(p.x) - 0.05f, Mathf.Abs(p.y + 0.85f) - 0.15f);
            return Mathf.Min(body, stem);
        });
        var puff = Puff();

        var (resource, graph) = New(Path);
        var level = new LevelInputs(graph);

        var fireflies = Particles(graph, Hlsl, "FireflyInit", "FireflyUpdate", 1200, 160f, dot, additive: true, bounds: level.Bounds);
        level.Area(fireflies.InitBlock);
        Set(fireflies.InitBlock, "color", Hex("#FFE9B8") * 3f);

        var pollen = Particles(graph, Hlsl, "PollenInit", "PollenUpdate", 2500, 250f, mote, additive: false, bounds: level.Bounds);
        level.Area(pollen.InitBlock);
        Set(pollen.InitBlock, "color", Hex("#FFF6DC"));

        var leaves = Particles(graph, Hlsl, "LeafInit", "LeafUpdate", 1400, 90f, leaf, additive: false, alphaClip: true, bounds: level.Bounds);
        level.Area(leaves.InitBlock);
        Set(leaves.InitBlock, "colorA", Hex("#4F8F3A"));
        Set(leaves.InitBlock, "colorB", Hex("#8DB840"));
        Set(leaves.InitBlock, "colorC", Hex("#D9A93A"));
        level.Ground.outputSlots[0].Link(Slot(leaves.UpdateBlock, "ground"));
        level.GroundMatrix.outputSlots[0].Link(Slot(leaves.UpdateBlock, "groundMatrix"));
        DeltaTime(graph, Slot(leaves.UpdateBlock, "deltaTime"));

        var mist = Particles(graph, Hlsl, "MistInit", "MistUpdate", 300, 14f, puff, additive: false, bounds: level.Bounds);
        level.OnWater(mist.InitBlock);
        Set(mist.InitBlock, "color", Hex("#D8EEE6"));
        DeltaTime(graph, Slot(mist.UpdateBlock, "deltaTime"));

        var splash = Particles(graph, Hlsl, "SplashInit", "SplashUpdate", 800, 160f, mote, additive: false, bounds: level.Bounds);
        level.Splashes.outputSlots[0].Link(Slot(splash.InitBlock, "splashes"));
        level.SplashCount.outputSlots[0].Link(Slot(splash.InitBlock, "splashCount"));
        Set(splash.InitBlock, "color", Hex("#EAFBF6"));
        DeltaTime(graph, Slot(splash.UpdateBlock, "deltaTime"));

        Save(resource, Path);
        Debug.Log($"Ambient graph built: {Path}");
    }

    static void BuildTidewrack()
    {
        var dot = Dot();
        var mote = Mote();
        var puff = Puff();

        var (resource, graph) = New(TidewrackPath);
        var level = new LevelInputs(graph);

        // Sand: pale grains in the sand's light color, blown along the beach
        var sand = Particles(graph, Hlsl, "SandInit", "SandUpdate", 1500, 320f, mote, additive: false, bounds: level.Bounds);
        level.Area(sand.InitBlock);
        Set(sand.InitBlock, "color", Hex("#F2E4C2"));

        // Glints: warm white twinkles on the shallows' surface (pl_wfc_kit's water at -0.25, just over it)
        var glints = Particles(graph, Hlsl, "GlintInit", "GlintUpdate", 600, 70f, dot, additive: true, bounds: level.Bounds);
        level.OnWater(glints.InitBlock);
        Set(glints.InitBlock, "surface", -0.25f);
        Set(glints.InitBlock, "color", Hex("#FFF8E8") * 2.2f);

        // Sea spray: a few white specks drifting in the sunlight over the beach (the pollen's drift)
        var spray = Particles(graph, Hlsl, "PollenInit", "PollenUpdate", 1000, 90f, mote, additive: false, bounds: level.Bounds);
        level.Area(spray.InitBlock);
        Set(spray.InitBlock, "color", Hex("#F6FBF8"));

        // Haze: a few thin puffs over the shallows
        var haze = Particles(graph, Hlsl, "MistInit", "MistUpdate", 120, 5f, puff, additive: false, bounds: level.Bounds);
        level.OnWater(haze.InitBlock);
        Set(haze.InitBlock, "color", Hex("#EAF6F2"));
        DeltaTime(graph, Slot(haze.UpdateBlock, "deltaTime"));

        Save(resource, TidewrackPath);
        Debug.Log($"Ambient graph built: {TidewrackPath}");
    }
}
