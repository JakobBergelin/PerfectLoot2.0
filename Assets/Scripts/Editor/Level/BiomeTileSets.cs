using System.Collections.Generic;
using System.IO;
using System.Linq;
using LevelGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the biome tile sets: every corner combination of floor, wall and liquid made by BiomeTileGenerator (no
/// Blender models), with floor textures drawn here, PerfectLoot/Comic materials in each biome's palette (see
/// Assets/ArtStyleTest/CLAUDE.md), liquid, glow and chasm materials, and an atmosphere per biome: key light, ambient,
/// fog and a post-processing profile. Tools/Level/Biomes/Build All rebuilds everything under Assets/Data/Level/Biomes;
/// Apply To Test Levels points the test levels at one biome each. Safe to run again.
/// </summary>
public static class BiomeTileSets
{
    const string Root = "Assets/Data/Level/Biomes";
    internal const string ComicEnv = "Assets/ArtStyleTest/Materials/ComicCathedral/CT_Stone.mat";
    internal const string ComicFloor = "Assets/ArtStyleTest/Materials/ComicCathedral/Ground_CT_Stone.mat";
    const string ComicGlow = "Assets/ArtStyleTest/Materials/ComicCathedral/CT_Flame.mat";
    const string SampleProfile = "Assets/Settings/SampleSceneProfile.asset";

    const int WaterLayer = 4;   // Blocks units, not projectiles
    const int GroundLayer = 6;
    const int WallLayer = 7;

    public enum FloorPattern { Slabs, Plates, Mud }
    public enum AmbientKind { None, Embers, Snow, Spores, Motes, Pollen }

    public class Biome
    {
        public string Name;
        public string TestScene;
        public WfcCornerRule Border = WfcCornerRule.NotWalkable;
        public BiomeTileGenerator.Style Style;
        public float LiquidFactor = 0.5f;

        public FloorPattern Pattern;
        public string Floor, FloorAlt, FloorGap;
        public string WallSide, WallTop, Bank, Rock, Accent, AccentGlow;
        public float AccentGlowStrength = 2.2f;
        public string EnvShadow;

        public bool Lava;
        public string Deep, Shallow, Foam, Ripple;
        public Color LavaGlow;
        public string Crust;
        public string ChasmRim, ChasmFog;
        public Color ChasmMist;
        public Color Glow;

        public string Key; public float KeyIntensity; public Vector3 KeyAngles = new Vector3(50f, 330f, 0f);
        public string AmbientSky, AmbientEquator, AmbientGround, Fog; public float FogDensity = 0.012f;
        public float Bloom = 0.35f, Saturation = 5f, Contrast = 8f, Vignette = 0.28f;
        public string ShadowTint, HighlightTint;
        // How far the shadows lean to ShadowTint and the highlights to HighlightTint (Shadows Midtones Highlights, 0 = off;
        // only set when the profile has none, then tuned in its inspector)
        public float Toning;
        // Tilt-shift blur at the top and bottom of the screen (TiltShift volume, pixels at 1080p, 0 = off; only set when the
        // profile has none, then tuned in its inspector)
        public float TiltShift;
        // Ink lines inside shapes and where things stand on the ground (InkEdges volume strength, 0 = off; only set when the
        // profile has none, then tuned in its inspector)
        public float InkEdges;
        public AmbientKind Ambient;
        // Sunlight through a canopy (CanopyLight volume: leaf and cloud shadows, 0 = off; only set when the profile has none, then tuned in its inspector) and low mist that thickens toward
        // the forest (HeightFog volume: Mist color, 0 = off)
        public float CanopyShade, MistIntensity; public string Mist;
        // The level's ambient VFX graph (fireflies, pollen, leaves, mist over the water, splashes; LevelAmbientGraph), an asset path;
        // it replaces the camera-following ambient particles
        public string AmbientGraph;
        // Marks painted on the floors (LevelDecalSet: moss, leaves, mud, flowers), an asset path
        public string Decals;

        // A forest kit (pl_wfc_kit's grass, trees and rope styles): colors for its own slots; null for biomes without them.
        // Path, Meadow and Bridge replace the colors the kit otherwise derives from the floor.
        public string Path, Meadow, Bridge, Flower, Trunk, Birch, Canopy, CanopyLight, CanopyWarm, Bush, Undergrowth, Rope;
        // Where its fish swim (AmbientLifeSet swimmers): just under the kit's water surface (pl_wfc_kit's water)
        public float SwimHeight = -0.43f;
        // A beach kit's open sea (its Ocean slot, the same water shader as the shallows): deep and shallow colors. A biome
        // with a sea gets a sea to the horizon as its backdrop instead of mist (BiomeKitBuilder.SaveSea). Null for others.
        public string OceanDeep, OceanShallow;
        public float SeaOpening;     // Half the width, in meters, of the sea plane's hole for the level: one cell in from its edge, inside the ocean
    }

    public static readonly Biome[] All =
    {
        new Biome
        {
            Name = "EmberDepths", TestScene = "TestKillEnemies", Ambient = AmbientKind.Embers, LiquidFactor = 0.75f,
            Style = new BiomeTileGenerator.Style { WallHeight = 3.2f, WallTopJitter = 0.55f, WallBulge = 0.32f, BoundaryNoise = 0.2f, GlowReach = 1.3f, Accent = BiomeTileGenerator.Accent.MagmaSeam, Feature = BiomeTileGenerator.FloorFeature.Cracks, RimRockChance = 0.3f },
            Pattern = FloorPattern.Slabs, Floor = "#3C2E3A", FloorAlt = "#382C38", FloorGap = "#221A24",
            WallSide = "#4E4A5E", WallTop = "#6E6880", Bank = "#2E2430", Rock = "#5E5A72", Accent = "#FF5418", AccentGlow = "#FF4A1C",
            EnvShadow = "#2E4252",
            Lava = true, Deep = "#6E1A12", LavaGlow = new Color(2.1f, 0.42f, 0.1f), Crust = "#1C1016",
            Glow = new Color(0.32f, 0.08f, 0.02f),
            Key = "#FFD8B0", KeyIntensity = 1.3f, AmbientSky = "#4E6274", AmbientEquator = "#2E3A48", AmbientGround = "#141418", Fog = "#1A2630", FogDensity = 0.012f,
            Bloom = 0.45f, ShadowTint = "#2E4252", HighlightTint = "#FFD8B0",
        },
        new Biome
        {
            Name = "DrownedMire", TestScene = "TestSurvive", Ambient = AmbientKind.Spores, LiquidFactor = 0.95f,
            Style = new BiomeTileGenerator.Style { WallHeight = 2.3f, WallTopJitter = 0.4f, WallBulge = 0.38f, WallRows = 2, BoundaryNoise = 0.24f, LiquidSurfaceY = -0.22f, GlowReach = 0.9f, Accent = BiomeTileGenerator.Accent.Mushrooms, Feature = BiomeTileGenerator.FloorFeature.Puddles, AccentChance = 0.22f, RimRockChance = 0.25f },
            Pattern = FloorPattern.Mud, Floor = "#3E3436", FloorAlt = "#3A4438", FloorGap = "#2A2428",
            WallSide = "#3E2E38", WallTop = "#3F4C3E", Bank = "#2A2428", Rock = "#6C6A7C", Accent = "#C8447E", AccentGlow = "#FF5FA8", AccentGlowStrength = 0.9f,
            EnvShadow = "#2C4450",
            Deep = "#12303A", Shallow = "#1C4A54", Foam = "#6FB8AE", Ripple = "#2C6A6E",
            Glow = new Color(0.04f, 0.16f, 0.15f),
            Key = "#F2DDB0", KeyIntensity = 1.2f, AmbientSky = "#56707A", AmbientEquator = "#344A4C", AmbientGround = "#1A1E24", Fog = "#20363C", FogDensity = 0.016f,
            Bloom = 0.35f, ShadowTint = "#2C4450", HighlightTint = "#F2DDB0",
        },
        new Biome
        {
            Name = "FrozenHollow", TestScene = "TestKillBoss", Ambient = AmbientKind.Snow, LiquidFactor = 0.6f,
            Style = new BiomeTileGenerator.Style { WallHeight = 3f, WallTopJitter = 0.6f, WallBulge = 0.2f, BoundaryNoise = 0.12f, NoiseScale = 1.1f, Accent = BiomeTileGenerator.Accent.Crystals, Feature = BiomeTileGenerator.FloorFeature.Cracks, AccentChance = 0.35f, CrownRocks = 4, RimRockChance = 0.2f },
            Pattern = FloorPattern.Plates, Floor = "#3A3F52", FloorAlt = "#363B4E", FloorGap = "#22263A",
            WallSide = "#6E7A94", WallTop = "#C6D2EA", Bank = "#2E3446", Rock = "#5C6680", Accent = "#3F74E0", AccentGlow = "#4A7CFF", AccentGlowStrength = 0.9f,
            EnvShadow = "#3A4468",
            Deep = "#0E1A33", Shallow = "#1A2E52", Foam = "#A8B8D8", Ripple = "#2A4470",
            Key = "#F0DCC8", KeyIntensity = 1.2f, AmbientSky = "#5A6684", AmbientEquator = "#323A54", AmbientGround = "#14161E", Fog = "#1A2034", FogDensity = 0.014f,
            Bloom = 0.35f, ShadowTint = "#3A4468", HighlightTint = "#F0DCC8",
        },
        new Biome
        {
            Name = "AbyssalRuins", TestScene = "TestReachExit", Ambient = AmbientKind.Motes, LiquidFactor = 1.1f,
            Style = new BiomeTileGenerator.Style { WallHeight = 2.4f, WallTopJitter = 0.7f, WallBulge = 0.08f, BoundaryNoise = 0.1f, Chasm = true, ChasmDepth = 12f, Feature = BiomeTileGenerator.FloorFeature.RuneCircle, GlowReach = 0.9f, RimRockChance = 0.2f, CrownRocks = 4 },
            Pattern = FloorPattern.Slabs, Floor = "#403C4A", FloorAlt = "#3C3846", FloorGap = "#262330",
            WallSide = "#565470", WallTop = "#8C88A8", Bank = "#2A2834", Rock = "#5E5A78", Accent = "#3FC4B4", AccentGlow = "#4FD6C8",
            EnvShadow = "#2A4448",
            Deep = "#0E2A30", Shallow = "#1A4A50", Foam = "#6FD6C8", Ripple = "#2C6A6E",
            ChasmRim = "#2A2834", ChasmFog = "#123E44", ChasmMist = new Color(0.3f, 1.1f, 1.0f),
            Glow = new Color(0.03f, 0.15f, 0.14f),
            Key = "#FFE6CC", KeyIntensity = 1.15f, AmbientSky = "#4A6670", AmbientEquator = "#2A3E44", AmbientGround = "#101418", Fog = "#0E2226", FogDensity = 0.014f,
            Bloom = 0.4f, ShadowTint = "#2A4448", HighlightTint = "#FFD8B0",
        },
        // The first dungeon: a bright, cozy forest. Jade greens (never the poison trait's acid green), warm sun, cool teal
        // shadows, rose and white flowers, bright teal water, and a light green-teal mist the world fades into.
        new Biome
        {
            Name = "BrightwaterHollow", TestScene = "BrightwaterHollow", Ambient = AmbientKind.Pollen, LiquidFactor = 0.6f,
            CanopyShade = 0.45f, Mist = "#B8DCD0", MistIntensity = 0.6f, Toning = 0.3f, TiltShift = 4f, InkEdges = 0.85f,
            AmbientGraph = "Assets/Data/Vfx/Graphs/BrightwaterHollow_Ambient.vfx",
            Decals = DecalBuilder.BrightwaterSet,
            Style = new BiomeTileGenerator.Style(),
            Pattern = FloorPattern.Mud, Floor = "#4E8A58", FloorAlt = "#3F7449", FloorGap = "#2E5A3C",
            WallSide = "#7E7A70", WallTop = "#9A968C", Bank = "#5E4634", Rock = "#8E8A80", Accent = "#E0709E", AccentGlow = "#FF8AB8", AccentGlowStrength = 0.25f,
            EnvShadow = "#3A5E6A",
            Deep = "#1E6A86", Shallow = "#3FA6BC", Foam = "#D2F0EE", Ripple = "#7CCAD6",
            ChasmFog = "#86B4A8",
            Key = "#FFE8C4", KeyIntensity = 1.35f, KeyAngles = new Vector3(48f, 320f, 0f),
            AmbientSky = "#8FB8C8", AmbientEquator = "#5E8A84", AmbientGround = "#2A3A30", Fog = "#9CC4B8", FogDensity = 0.009f,
            Bloom = 0.3f, Saturation = 4f, Contrast = 6f, Vignette = 0.18f, ShadowTint = "#3A5E6A", HighlightTint = "#FFE8C4",
            Path = "#8E7656", Meadow = "#5E9A62", Bridge = "#9A6A42", Flower = "#F4EEDC", Trunk = "#6A4A36", Birch = "#E8E2D2",
            Canopy = "#3E8A66", CanopyLight = "#6AB27A", CanopyWarm = "#95AE5C", Bush = "#3A7A56", Undergrowth = "#2C5642", Rope = "#D6BE88",
        },
        // The second dungeon: a sunny beach. Warm pale sand, sage dune grass, jade palms, turquoise shallows over sand, a
        // deeper blue sea out to a light sea haze, teal shadows, rose shells (a free accent) and bleached driftwood.
        new Biome
        {
            Name = "TidewrackDunes", TestScene = "TidewrackDunes", LiquidFactor = 1f, SwimHeight = -0.23f,
            SeaOpening = 60f,     // Its 26-cell level reaches 65 m from the center: the sea plane covers the outer cell of ocean and beyond
            CanopyShade = 0.25f, Mist = "#D6EEEA", MistIntensity = 0.35f, Toning = 0.3f, TiltShift = 4f, InkEdges = 0.85f,
            AmbientGraph = "Assets/Data/Vfx/Graphs/TidewrackDunes_Ambient.vfx",
            Decals = DecalBuilder.TidewrackSet,
            Style = new BiomeTileGenerator.Style(),
            Pattern = FloorPattern.Mud, Floor = "#DCC594", FloorAlt = "#C9AE7E", FloorGap = "#A88E66",
            WallSide = "#A39A8C", WallTop = "#BEB6A6", Bank = "#A88C60", Rock = "#9C9486", Accent = "#EE88A6", AccentGlow = "#FF9CB8", AccentGlowStrength = 0.15f,
            EnvShadow = "#3E6A78",
            Deep = "#1E9CB0", Shallow = "#5CD6CC", Foam = "#F4FBF6", Ripple = "#9CE6DE",
            OceanDeep = "#16618E", OceanShallow = "#2A98B6",
            ChasmFog = "#2A7898",
            Key = "#FFF0D2", KeyIntensity = 1.45f, KeyAngles = new Vector3(52f, 310f, 0f),
            AmbientSky = "#9CCCE0", AmbientEquator = "#7AAAA6", AmbientGround = "#6A5A44", Fog = "#BEE0E4", FogDensity = 0.008f,
            Bloom = 0.3f, Saturation = 4f, Contrast = 6f, Vignette = 0.16f, ShadowTint = "#3E6A78", HighlightTint = "#FFF0D2",
            Meadow = "#B2B47A", Bridge = "#A87A4E", Flower = "#F6ECD8", Trunk = "#8A6A4A", Birch = "#DACEBA",
            Canopy = "#3E9A70", CanopyLight = "#72BE7E", CanopyWarm = "#B0BC5E", Bush = "#8EA86A", Undergrowth = "#B8A878", Rope = "#D6BE88",
        },
    };

    [MenuItem("Tools/Level/Biomes/Build All Biome Tile Sets")]
    public static void BuildAll()
    {
        foreach (var biome in All) Build(biome);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Level/Biomes/Apply Biomes To Test Levels")]
    public static void ApplyToTestLevels()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (var biome in All) ApplyToScene(biome, $"Assets/Scenes/{biome.TestScene}.unity", $"Assets/Scenes/{biome.TestScene}/Entities.unity");
    }

    // ---------- tile set ----------

    public static WfcTileSet Build(Biome biome)
    {
        // A biome with a Blender kit (ArtSource/Tools/pl_wfc_kit.py) is built from it
        if (BiomeKitBuilder.HasKit(biome)) return BiomeKitBuilder.Build(biome);

        string folder = $"{Root}/{biome.Name}";
        EnsureFolder(folder);
        EnsureFolder(folder + "/Tiles");
        EnsureFolder(folder + "/Materials");

        var materials = BuildMaterials(biome, folder);

        // All meshes of the biome live in one container asset, rebuilt from scratch each time
        string meshesPath = $"{folder}/{biome.Name}_Meshes.asset";
        AssetDatabase.DeleteAsset(meshesPath);
        var container = new Mesh { name = biome.Name + "_Meshes" };
        AssetDatabase.CreateAsset(container, meshesPath);

        string setPath = $"{folder}/{biome.Name}TileSet.asset";
        var tileSet = AssetDatabase.LoadAssetAtPath<WfcTileSet>(setPath);
        if (tileSet == null)
        {
            tileSet = ScriptableObject.CreateInstance<WfcTileSet>();
            AssetDatabase.CreateAsset(tileSet, setPath);
        }
        tileSet.Tiles.Clear();
        tileSet.Pieces.Clear();

        var corners = new WfcTerrain[4];
        var rotated = new WfcTerrain[4];
        int combinations = (int)Mathf.Pow(WfcTerrains.Count, 4);
        for (int code = 0; code < combinations; code++)
        {
            WfcRotation.Decode(code, corners);
            bool canonical = true;
            for (int r = 1; r < 4 && canonical; r++)
            {
                WfcRotation.RotateCorners(corners, r, rotated);
                canonical = WfcRotation.Code(rotated) >= code;
            }
            if (!canonical) continue;

            string letters = new string(corners.Select(WfcTerrains.Letter).ToArray());
            float weight = Weight(corners, biome.LiquidFactor);
            bool allFloor = letters == "FFFF", allWall = letters == "WWWW";
            if (allFloor)
            {
                AddTile(tileSet, biome, container, materials, folder, "Tile_FFFF", corners, weight * 0.52f, 1000, false);
                AddTile(tileSet, biome, container, materials, folder, "Tile_FFFF_Alt", corners, weight * 0.36f, 1001, true);
                AddTile(tileSet, biome, container, materials, folder, "Tile_FFFF_Var", corners, weight * 0.12f, 1002, false);
            }
            else if (allWall)
            {
                AddTile(tileSet, biome, container, materials, folder, "Tile_WWWW", corners, weight * 0.5f, 2000, false);
                AddTile(tileSet, biome, container, materials, folder, "Tile_WWWW_Var", corners, weight * 0.5f, 2001, false);
            }
            else AddTile(tileSet, biome, container, materials, folder, "Tile_" + letters, corners, weight, code + 17, false);
        }

        EditorUtility.SetDirty(container);
        EditorUtility.SetDirty(tileSet);
        AssetDatabase.SaveAssets();
        Debug.Log($"Biome {biome.Name}: {tileSet.Tiles.Count} tiles written to {setPath}.", tileSet);
        return tileSet;
    }

    // A tile weighs the product of its corners' factors: mostly floor, some wall, liquid as the biome likes
    static float Weight(WfcTerrain[] corners, float liquidFactor)
    {
        float weight = 1f;
        foreach (var c in corners) weight *= c == WfcTerrain.Walkable ? 4f : c == WfcTerrain.NotWalkable ? 1f : liquidFactor;
        return weight;
    }

    static void AddTile(WfcTileSet set, Biome biome, Mesh container, Dictionary<BiomeTileGenerator.Part, Material> materials,
                        string folder, string name, WfcTerrain[] corners, float weight, int seed, bool floorAlt)
    {
        var generator = new BiomeTileGenerator(biome.Style, (WfcTerrain[])corners.Clone(), seed + StableHash(biome.Name));
        generator.Build(floorAlt, feature: name == "Tile_FFFF_Var");

        var root = new GameObject(name);
        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = Store(container, generator.Visual, name + "_Visual");
        visual.AddComponent<MeshRenderer>().sharedMaterials = generator.VisualParts.Select(p => materials[p]).ToArray();

        void Collider(Mesh mesh, string suffix, int layer, bool ground)
        {
            if (mesh == null) return;
            var go = new GameObject(suffix) { layer = layer };
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = Store(container, mesh, $"{name}_{suffix}");
            if (ground) go.AddComponent<GroundAuthoring>();
        }
        Collider(generator.Ground, "ColGround", GroundLayer, true);
        Collider(generator.Wall, "ColWall", WallLayer, false);
        Collider(generator.LiquidSurface, "ColLiquidSurface", WaterLayer, true);
        Collider(generator.LiquidBlocker, "ColLiquidBlocker", WaterLayer, false);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/Tiles/{name}.prefab");
        Object.DestroyImmediate(root);
        set.Tiles.Add(new WfcTile
        {
            Name = name, Prefab = prefab, Weight = weight, AllowRotations = true,
            SouthWest = (int)corners[0], SouthEast = (int)corners[1], NorthEast = (int)corners[2], NorthWest = (int)corners[3],
        });
    }

    static Mesh Store(Mesh container, Mesh mesh, string name)
    {
        mesh.name = name;
        AssetDatabase.AddObjectToAsset(mesh, container);
        return mesh;
    }

    // ---------- materials ----------

    internal static Dictionary<BiomeTileGenerator.Part, Material> BuildMaterials(Biome b, string folder)
    {
        string m = folder + "/Materials";
        var floorA = FloorTexture(b, folder, "FloorA", b.Floor, 11);
        var floorB = FloorTexture(b, folder, "FloorB", b.FloorAlt, 23);
        var shadow = Hex(b.EnvShadow);

        var result = new Dictionary<BiomeTileGenerator.Part, Material>
        {
            [BiomeTileGenerator.Part.Floor] = Comic(ComicFloor, $"{m}/{b.Name}_Floor.mat", Color.white, shadow, floorA),
            [BiomeTileGenerator.Part.FloorAlt] = Comic(ComicFloor, $"{m}/{b.Name}_FloorAlt.mat", Color.white, shadow, floorB),
            [BiomeTileGenerator.Part.WallSide] = Comic(ComicEnv, $"{m}/{b.Name}_WallSide.mat", Hex(b.WallSide), shadow),
            [BiomeTileGenerator.Part.WallTop] = Comic(ComicEnv, $"{m}/{b.Name}_WallTop.mat", Hex(b.WallTop), shadow),
            [BiomeTileGenerator.Part.Bank] = Comic(ComicEnv, $"{m}/{b.Name}_Bank.mat", Hex(b.Bank), shadow),
            [BiomeTileGenerator.Part.Rock] = Comic(ComicEnv, $"{m}/{b.Name}_Rock.mat", Hex(b.Rock), shadow),
            [BiomeTileGenerator.Part.Accent] = Accent(b, $"{m}/{b.Name}_Accent.mat"),
        };

        var liquid = Load($"{m}/{b.Name}_Liquid.mat", "PerfectLoot/Liquid");
        if (b.Lava)
        {
            liquid.SetFloat("_Mode", 1f);
            liquid.DisableKeyword("_MODE_WATER");
            liquid.EnableKeyword("_MODE_LAVA");
            liquid.SetColor("_DeepColor", Hex(b.Deep));
            liquid.SetColor("_GlowColor", b.LavaGlow);
            liquid.SetColor("_CrustColor", Hex(b.Crust));
            liquid.SetFloat("_CrustAmount", 0.42f);
            liquid.SetFloat("_FoamWidth", 0.22f);
            liquid.SetFloat("_FlowSpeed", 0.18f);
        }
        else if (b.Deep != null)
        {
            liquid.SetFloat("_Mode", 0f);
            liquid.EnableKeyword("_MODE_WATER");
            liquid.DisableKeyword("_MODE_LAVA");
            liquid.SetColor("_DeepColor", Hex(b.Deep));
            liquid.SetColor("_ShallowColor", Hex(b.Shallow));
            liquid.SetColor("_FoamColor", Hex(b.Foam));
            liquid.SetColor("_RippleColor", Hex(b.Ripple));
            liquid.SetFloat("_FlowSpeed", 0.2f);
        }
        result[BiomeTileGenerator.Part.Liquid] = liquid;

        var glow = Load($"{m}/{b.Name}_Glow.mat", "PerfectLoot/Glow");
        glow.SetColor("_Color", b.Glow);
        glow.SetFloat("_Reach", Mathf.Max(0.1f, b.Style.GlowReach));
        glow.SetFloat("_Flicker", b.Lava ? 0.3f : 0.12f);
        result[BiomeTileGenerator.Part.Glow] = glow;

        var chasm = Load($"{m}/{b.Name}_Chasm.mat", "PerfectLoot/Chasm");
        chasm.SetColor("_RimColor", Hex(b.ChasmRim ?? b.Bank));
        chasm.SetColor("_FogColor", Hex(b.ChasmFog ?? b.Fog));
        chasm.SetColor("_MistColor", b.ChasmMist);
        chasm.SetFloat("_Depth", Mathf.Max(2f, b.Style.ChasmDepth * 0.65f));
        result[BiomeTileGenerator.Part.Chasm] = chasm;

        foreach (var material in result.Values) EditorUtility.SetDirty(material);
        return result;
    }

    internal static Material Comic(string template, string path, Color color, Color shadow, Texture2D texture = null)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(template));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetColor("_ShadowColor", shadow);
        material.SetTexture("_BaseMap", texture);
        // Floors take decals (moss, mud, scorch, slime trails); walls, rocks and props don't
        material.SetFloat("_DecalReceive", template == ComicFloor ? 1f : 0f);
        return material;
    }

    static Material Accent(Biome b, string path)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(ComicGlow));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", Hex(b.Accent));
        material.SetColor("_EmissionColor", Hex(b.AccentGlow) * b.AccentGlowStrength);
        material.SetTexture("_EmissionMap", Texture2D.whiteTexture);
        material.SetFloat("_EmissionPulse", 0.25f);
        material.SetFloat("_PatternStrength", 0f);
        material.SetFloat("_OutlineWidth", 2.5f);
        material.EnableKeyword("_EMISSION");
        return material;
    }

    static Material Load(string path, string shader)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    // ---------- floor textures ----------

    /// <summary>
    /// A 512 px floor texture covering one tile. Slabs/Plates: irregular stones with dark seams, including a seam along
    /// every border so tiles meet cleanly in any rotation. Mud: patches of mud and moss split by soft cracks.
    /// </summary>
    static Texture2D FloorTexture(Biome b, string folder, string name, string baseHex, int seed)
    {
        const int size = 512;
        string path = $"{folder}/Materials/{b.Name}_{name}.png";
        var random = new System.Random(seed + b.Name.Length * 31);
        int cells = b.Pattern == FloorPattern.Plates ? 3 : b.Pattern == FloorPattern.Mud ? 5 : 4;
        float gap = b.Pattern == FloorPattern.Mud ? 5f : b.Pattern == FloorPattern.Plates ? 4f : 6f;
        var points = new List<Vector2>();
        var tones = new List<float>();
        var alt = new List<bool>();
        float cell = size / (float)cells;
        for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
            {
                points.Add(new Vector2((x + 0.2f + (float)random.NextDouble() * 0.6f) * cell, (y + 0.2f + (float)random.NextDouble() * 0.6f) * cell));
                tones.Add(0.9f + (float)random.NextDouble() * 0.16f);
                alt.Add(random.NextDouble() < 0.4);
            }

        Color baseColor = Hex(baseHex), gapColor = Hex(b.FloorGap), altColor = Hex(b.Pattern == FloorPattern.Mud ? b.FloorAlt : baseHex);
        var pixels = new Color32[size * size];
        for (int py = 0; py < size; py++)
            for (int px = 0; px < size; px++)
            {
                var p = new Vector2(px + 0.5f, py + 0.5f);
                float f1 = float.MaxValue, f2 = float.MaxValue; int nearest = 0;
                for (int i = 0; i < points.Count; i++)
                {
                    float d = Vector2.Distance(p, points[i]);
                    if (d < f1) { f2 = f1; f1 = d; nearest = i; }
                    else if (d < f2) f2 = d;
                }
                float edge = (f2 - f1) * 0.5f;
                float border = Mathf.Min(Mathf.Min(p.x, size - p.x), Mathf.Min(p.y, size - p.y));
                float seam = Mathf.Min(edge, border * 2f);
                float grain = Mathf.PerlinNoise(px * 0.06f + seed, py * 0.06f) * 0.06f - 0.03f;
                Color c = alt[nearest] ? altColor : baseColor;
                c *= (tones[nearest] + grain) * 0.85f;
                if (seam < gap) c = gapColor;
                else if (seam < gap * 2.2f && b.Pattern != FloorPattern.Mud) c *= 1.06f;    // a faint lit lip along each seam
                c.a = 1f;
                pixels[px + py * size] = c;
            }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.maxTextureSize = 512;
        importer.sRGBTexture = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- atmosphere ----------

    /// <summary>The biome's post-processing: a copy of the sample profile with its bloom, grading and vignette.</summary>
    static VolumeProfile BuildProfile(Biome b)
    {
        string path = $"{Root}/{b.Name}/{b.Name}_Volume.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            AssetDatabase.CopyAsset(SampleProfile, path);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        }
        if (profile.TryGet<Bloom>(out var bloom))
        {
            bloom.intensity.Override(b.Bloom);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.65f);
        }
        if (profile.TryGet<Vignette>(out var vignette)) vignette.intensity.Override(b.Vignette);
        var grading = Get<ColorAdjustments>(profile);
        grading.saturation.Override(b.Saturation);
        grading.contrast.Override(b.Contrast);
        // No split toning: it tints the whole image around one balance point and turned every biome brown. Shadows
        // Midtones Highlights tints the shadows and highlights only and leaves the midtones (the accents) alone.
        if (profile.TryGet<SplitToning>(out var split)) split.active = false;
        if (b.Toning > 0f && !profile.Has<ShadowsMidtonesHighlights>()) ApplyToning(b, profile);
        if (profile.TryGet<MotionBlur>(out var blur)) blur.active = false;
        // Canopy light and mist are only filled in the first time: after that they're tuned in the profile's inspector
        if (b.CanopyShade > 0f && !profile.Has<global::CanopyLight>()) Get<global::CanopyLight>(profile).strength.Override(b.CanopyShade);
        if (b.MistIntensity > 0f && !profile.Has<HeightFog>())
        {
            var mist = Get<HeightFog>(profile);
            mist.intensity.Override(b.MistIntensity);
            if (b.Mist != null) mist.color.Override(Hex(b.Mist));
        }
        if (b.TiltShift > 0f && !profile.Has<global::TiltShift>()) Get<global::TiltShift>(profile).strength.Override(b.TiltShift);
        if (b.InkEdges > 0f && !profile.Has<global::InkEdges>()) Get<global::InkEdges>(profile).strength.Override(b.InkEdges);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    /// <summary>
    /// Cool shadows and warm highlights (Shadows Midtones Highlights): the biome's ShadowTint and HighlightTint, at its
    /// brightest (only the hue counts), Toning of the way from neutral. Filled in once, then tuned in the profile's inspector.
    /// </summary>
    public static void ApplyToning(Biome b, VolumeProfile profile)
    {
        static Vector4 Wheel(string hex, float amount)
        {
            var c = Hex(hex);
            var hue = (Vector3)(Vector4)c / Mathf.Max(c.r, c.g, c.b, 1e-4f);
            var tint = Vector3.Lerp(Vector3.one, hue, amount);
            return new Vector4(tint.x, tint.y, tint.z, 0f);
        }
        var smh = Get<ShadowsMidtonesHighlights>(profile);
        smh.shadows.Override(Wheel(b.ShadowTint, b.Toning));
        smh.highlights.Override(Wheel(b.HighlightTint, b.Toning));
        EditorUtility.SetDirty(profile);
    }

    static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet<T>(out var component)) return component;
        component = profile.Add<T>(true);
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    /// <summary>Points the scene's level at the biome and gives it the biome's light, ambient, fog and post-processing.</summary>
    public static void ApplyToScene(Biome b, string scenePath, string subscenePath)
    {
        var tileSet = AssetDatabase.LoadAssetAtPath<WfcTileSet>($"{Root}/{b.Name}/{b.Name}TileSet.asset") ?? Build(b);
        var profile = BuildProfile(b);
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.type != LightType.Directional) continue;
            light.color = Hex(b.Key);
            light.intensity = b.KeyIntensity;
            light.transform.rotation = Quaternion.Euler(b.KeyAngles);
            light.shadows = LightShadows.Soft;
            EditorUtility.SetDirty(light);
        }
        foreach (var volume in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
        {
            if (!volume.isGlobal) continue;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex(b.AmbientSky);
        RenderSettings.ambientEquatorColor = Hex(b.AmbientEquator);
        RenderSettings.ambientGroundColor = Hex(b.AmbientGround);
        foreach (var old in scene.GetRootGameObjects().Where(go => go.name.StartsWith("Ambient_") || go.name.EndsWith("_Ambient")).ToList()) Object.DestroyImmediate(old);
        var ambient = b.AmbientGraph == null ? BuildAmbient(b) : null;
        if (ambient != null) SceneManager.MoveGameObjectToScene((GameObject)PrefabUtility.InstantiatePrefab(ambient), scene);
        RenderSettings.skybox = FogSky();
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex(b.Fog);
        RenderSettings.fogDensity = b.FogDensity;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        var subscene = EditorSceneManager.OpenScene(subscenePath, OpenSceneMode.Additive);
        foreach (var root in subscene.GetRootGameObjects())
            foreach (var layout in root.GetComponentsInChildren<LevelLayoutAuthoring>(true))
            {
                layout.TileSet = tileSet;
                layout.Border = b.Border;
                // Kit tile sets have Background tiles: a ring of scenery around the level, wider when a backdrop sinks it away
                layout.Backdrop = BiomeKitBuilder.Backdrop(b);
                layout.AmbientLife = BiomeKitBuilder.AmbientLife(b);
                layout.AmbientGraph = b.AmbientGraph != null ? AssetDatabase.LoadAssetAtPath<UnityEngine.VFX.VisualEffectAsset>(b.AmbientGraph) : null;
                layout.Decals = b.Decals != null ? AssetDatabase.LoadAssetAtPath<LevelDecalSet>(b.Decals) : null;
                layout.BackgroundRing = !BiomeKitBuilder.HasKit(b) ? 0 : layout.Backdrop != null ? 5 : 3;
                layout.BackgroundBorder = WfcCornerRule.NotWalkable;
                EditorUtility.SetDirty(layout);
            }
        EditorSceneManager.MarkSceneDirty(subscene);
        EditorSceneManager.SaveScene(subscene);
        EditorSceneManager.CloseScene(subscene, true);
        Debug.Log($"{scenePath} now uses the {b.Name} biome.");
    }

    // ---------- ambient particles ----------

    /// <summary>
    /// A world-space particle volume that follows the camera's view (AmbientParticlesFollow): embers rising off the lava,
    /// snow, spores or motes rising out of the chasm. Saved as a prefab beside the tile set.
    /// </summary>
    static GameObject BuildAmbient(Biome b)
    {
        if (b.Ambient == AmbientKind.None) return null;
        string folder = $"{Root}/{b.Name}";
        var material = Load($"{folder}/Materials/{b.Name}_Ambient.mat", "Universal Render Pipeline/Particles/Unlit");
        material.SetTexture("_BaseMap", ParticleDot());
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", b.Ambient == AmbientKind.Snow ? 0f : 2f);   // Snow: alpha blend; glowing kinds: additive
        material.SetFloat("_SrcBlend", b.Ambient == AmbientKind.Snow ? (float)BlendMode.SrcAlpha : (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", b.Ambient == AmbientKind.Snow ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(material);

        var root = new GameObject("Ambient_" + b.Name);
        root.AddComponent<AmbientParticlesFollow>().GroundHeight = 0f;
        var system = root.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.gravityModifier = 0f;
        var emission = system.emission;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        var noise = system.noise;
        noise.enabled = true;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.2f;
        var color = system.colorOverLifetime;
        color.enabled = true;
        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = 0.05f;

        Color tint; float rate, size, life;
        switch (b.Ambient)
        {
            case AmbientKind.Embers:
                tint = new Color(2.4f, 0.55f, 0.12f); rate = 70f; size = 0.11f; life = 6f;
                shape.position = new Vector3(0f, 0.2f, 0f); shape.scale = new Vector3(44f, 0.5f, 44f);
                velocity.y = new ParticleSystem.MinMaxCurve(0.5f, 1.4f); noise.strength = 0.6f;
                break;
            case AmbientKind.Snow:
                tint = new Color(0.86f, 0.9f, 1f); rate = 380f; size = 0.13f; life = 9f;
                shape.position = new Vector3(0f, 11f, 0f); shape.scale = new Vector3(48f, 1f, 48f);
                velocity.y = new ParticleSystem.MinMaxCurve(-1.6f, -0.9f); noise.strength = 0.45f;
                break;
            case AmbientKind.Spores:
                tint = new Color(1.3f, 0.45f, 0.75f); rate = 45f; size = 0.08f; life = 8f;
                shape.position = new Vector3(0f, 1.2f, 0f); shape.scale = new Vector3(44f, 2.4f, 44f);
                velocity.y = new ParticleSystem.MinMaxCurve(0.05f, 0.25f); noise.strength = 0.5f;
                break;
            case AmbientKind.Pollen:
                // Soft warm specks drifting in the sunlight, about head high
                tint = new Color(1.25f, 1.15f, 0.85f); rate = 40f; size = 0.07f; life = 10f;
                shape.position = new Vector3(0f, 1.8f, 0f); shape.scale = new Vector3(44f, 3f, 44f);
                velocity.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f); noise.strength = 0.35f;
                break;
            default:
                tint = new Color(0.35f, 1.3f, 1.2f); rate = 55f; size = 0.08f; life = 8f;
                shape.position = new Vector3(0f, -3f, 0f); shape.scale = new Vector3(48f, 4f, 48f);
                velocity.y = new ParticleSystem.MinMaxCurve(0.4f, 1f); noise.strength = 0.4f;
                break;
        }
        velocity.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f);
        main.startSpeed = 0f;
        // Particle colors are 8 bit, so the HDR glow goes on the material and the particles stay white
        material.SetColor("_BaseColor", tint);
        main.startColor = Color.white;
        emission.rateOverTime = rate;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{b.Name}_Ambient.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>A soft round 64 px dot for particles, drawn once.</summary>
    static Texture2D ParticleDot()
    {
        string path = $"{Root}/PL_ParticleDot.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                float a = Mathf.Clamp01(1f - d);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>The shared sky material that shows the scene's fog color (PerfectLoot/FogSky).</summary>
    static Material FogSky()
    {
        const string path = "Assets/ArtStyleTest/Materials/PL_FogSky.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("PerfectLoot/FogSky"));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ---------- helpers ----------

    static int StableHash(string text)
    {
        int hash = 17;
        foreach (char c in text) hash = hash * 31 + c;
        return hash % 997;
    }

    internal static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.magenta;

    internal static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
