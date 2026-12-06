using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LevelGeneration;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Builds a biome's WFC tile set from its Blender kit (ArtSource/Tools/pl_wfc_kit.py, exported to
/// Assets/Data/Level/Biomes/&lt;Biome&gt;/Models): kit.json lists the corner and edge connections and every tile (corners, edges,
/// weight, background, mirroring, looks); each model's FBX holds the visual mesh and its colliders, named by suffix. Makes a
/// prefab per model with the biome's materials on its slots (slots.txt) and colliders on the game's layers, then fills the
/// biome's tile set (same asset, so scenes keep it). BiomeTileSets.Build uses it for every biome with a kit.
/// </summary>
public static class BiomeKitBuilder
{
    const string Root = "Assets/Data/Level/Biomes";
    const int WaterLayer = 4;   // Blocks units, not projectiles
    const int GroundLayer = 6;
    const int WallLayer = 7;

    [Serializable] class Kit { public KitCorner[] corners; public KitEdge[] edges; public KitTile[] tiles; public KitPiece[] pieces; }
    [Serializable] class KitPiece { public string name, model; public int[] size, corners; }
    [Serializable] class KitCorner { public int id; public string name; public string terrain; public float height; public int higher; }
    [Serializable] class KitEdge { public int id; public string name; public bool walkable; }
    [Serializable] class KitTile { public string name, model; public int[] corners, edges; public float weight; public bool background, mirror, walkThrough; public string[] looks; }

    static string ModelsFolder(BiomeTileSets.Biome biome) => $"{Root}/{biome.Name}/Models";

    public static bool HasKit(BiomeTileSets.Biome biome) => File.Exists($"{ModelsFolder(biome)}/kit.json");

    public static WfcTileSet Build(BiomeTileSets.Biome biome)
    {
        string folder = $"{Root}/{biome.Name}";
        string models = ModelsFolder(biome);
        BiomeTileSets.EnsureFolder(folder + "/KitTiles");
        BiomeTileSets.EnsureFolder(folder + "/Materials");
        AssetDatabase.Refresh();
        ConfigureImports(models);

        var kit = JsonUtility.FromJson<Kit>(File.ReadAllText($"{models}/kit.json"));
        var materials = SlotMaterials(biome, folder);
        var slots = ReadSlots(models);

        // A prefab per model (looks included)
        var prefabs = new Dictionary<string, GameObject>();
        var pieces = kit.pieces ?? Array.Empty<KitPiece>();
        foreach (var name in kit.tiles.SelectMany(t => t.looks.Prepend(t.model)).Concat(pieces.Select(p => p.model)).Distinct())
            prefabs[name] = SavePrefab(name, models, folder + "/KitTiles", slots, materials);

        string setPath = $"{folder}/{biome.Name}TileSet.asset";
        var tileSet = AssetDatabase.LoadAssetAtPath<WfcTileSet>(setPath);
        if (tileSet == null)
        {
            tileSet = ScriptableObject.CreateInstance<WfcTileSet>();
            AssetDatabase.CreateAsset(tileSet, setPath);
        }
        tileSet.CornerConnections = kit.corners.Select(c => new WfcCornerConnection
        {
            Id = c.id, Name = c.name, Height = c.height, Higher = c.higher,
            Terrain = (WfcTerrain)Enum.Parse(typeof(WfcTerrain), c.terrain), Color = ConnectionColor(c),
        }).ToList();
        tileSet.EdgeConnections = kit.edges.Select(e => new WfcEdgeConnection
        {
            Id = e.id, Name = e.name, Walkable = e.walkable, Color = e.walkable ? new Color(0.85f, 0.85f, 0.85f) : new Color(0.8f, 0.35f, 0.25f),
        }).ToList();
        tileSet.Tiles = kit.tiles.Select(t => new WfcTile
        {
            Name = t.name, Prefab = prefabs[t.model], Weight = t.weight, AllowRotations = true, AllowMirror = t.mirror, Background = t.background, WalkThrough = t.walkThrough,
            SouthWest = t.corners[0], SouthEast = t.corners[1], NorthEast = t.corners[2], NorthWest = t.corners[3],
            South = t.edges[0], East = t.edges[1], North = t.edges[2], West = t.edges[3],
            Looks = t.looks.Select(l => prefabs[l]).ToList(),
        }).ToList();
        // Set pieces (pl_wfc_kit build_piece): placed by hand or as landmarks, by their index in this list
        tileSet.Pieces = pieces.Select(p => new WfcPiece
        {
            Name = p.name, Prefab = prefabs[p.model], Size = new Vector2Int(p.size[0], p.size[1]), CornerIds = p.corners.ToList(),
        }).ToList();
        tileSet.EnsureConnections();
        EditorUtility.SetDirty(tileSet);
        var backdrop = BuildBackdrop(biome, folder, materials);
        BuildAmbientLife(biome, folder);
        AssetDatabase.SaveAssets();
        Debug.Log($"Biome {biome.Name}: {tileSet.Tiles.Count} kit tiles ({prefabs.Count} models), {tileSet.CornerConnections.Count} corner and " +
                  $"{tileSet.EdgeConnections.Count} edge connections, written to {setPath}" +
                  (backdrop != null ? $"; backdrop with {backdrop.Pieces.Length} pieces." : "."), tileSet);
        return tileSet;
    }

    // object|slot,slot,... per line (pl_wfc_kit / pl_backdrop exports)
    static Dictionary<string, string[]> ReadSlots(string models) =>
        File.ReadAllLines($"{models}/slots.txt").Where(l => !l.StartsWith("#") && l.Contains("|"))
            .ToDictionary(l => l.Split('|')[0], l => l.Split('|')[1].Split(','));

    /// <summary>The biome's backdrop (LevelBackdrop), or null when it has none.</summary>
    public static LevelBackdrop Backdrop(BiomeTileSets.Biome biome) => AssetDatabase.LoadAssetAtPath<LevelBackdrop>($"{Root}/{biome.Name}/{biome.Name}Backdrop.asset");

    /// <summary>
    /// The biome's backdrop from its Blender pieces (Models/Backdrop, ArtSource/Tools/pl_backdrop.py): a prefab per piece,
    /// the mist prefab, and the LevelBackdrop asset (same asset on rebuilds, so tuned values stay; its colors and prefabs
    /// are refreshed). Null when the biome has no pieces.
    /// </summary>
    static LevelBackdrop BuildBackdrop(BiomeTileSets.Biome biome, string folder, Dictionary<string, Material> materials)
    {
        string models = ModelsFolder(biome) + "/Backdrop";
        if (!File.Exists($"{models}/slots.txt")) return null;
        BiomeTileSets.EnsureFolder(folder + "/Backdrop");
        var slots = ReadSlots(models);
        var pieces = slots.Keys.OrderBy(n => n).Select(n => SavePrefab(n, models, folder + "/Backdrop", slots, materials)).ToArray();

        string path = $"{folder}/{biome.Name}Backdrop.asset";
        var backdrop = AssetDatabase.LoadAssetAtPath<LevelBackdrop>(path);
        bool sea = biome.OceanDeep != null;
        if (backdrop == null)
        {
            backdrop = ScriptableObject.CreateInstance<LevelBackdrop>();
            if (sea)
            {
                backdrop.FadeStart = 4f;
                backdrop.PieceCount = 18;
                backdrop.PieceSpacing = 18f;
            }
            AssetDatabase.CreateAsset(backdrop, path);
        }
        if (sea)
        {
            // A sea to the horizon: the ring of open sea lies level (no sink) and the sea plane runs on from it at the same
            // height; the islands and sea stacks stand on it (pl_backdrop's beach pieces have their pivot at the waterline)
            backdrop.RingSink = 0f;
            backdrop.PieceDepth = Vector2.one * SeaDepth;
        }
        // The chasm's fog: the drop, the sunk ring and the sky below the horizon all become this one color
        backdrop.AbyssColor = BiomeTileSets.Hex(biome.ChasmFog ?? biome.Fog);
        backdrop.Mist = sea ? SaveSea(biome, folder, materials["Ocean"]) : SaveMist(biome, folder);
        backdrop.Pieces = pieces;
        EditorUtility.SetDirty(backdrop);
        return backdrop;
    }

    /// <summary>The biome's small animals (AmbientLifeSet), or null when it has none.</summary>
    public static AmbientLifeSet AmbientLife(BiomeTileSets.Biome biome) => AssetDatabase.LoadAssetAtPath<AmbientLifeSet>($"{Root}/{biome.Name}/{biome.Name}AmbientLife.asset");

    // Colors of the creatures' parts (pl_critters.py slots), and how each kind lives when the asset is first made
    static readonly Dictionary<string, string> CritterColors = new Dictionary<string, string>
    {
        ["CritterFur"] = "#A8683E", ["CritterFurLight"] = "#E8D2B0", ["CritterFurGrey"] = "#8C7A68", ["CritterFeather"] = "#5A6EA8",
        ["CritterFeatherLight"] = "#E8C8A0", ["CritterBeak"] = "#D8A040", ["CritterEye"] = "#151018", ["CritterFish"] = "#1E4E62",
        ["CritterShell"] = "#D06A5C", ["CritterShellLight"] = "#F0C8A8", ["CritterGull"] = "#EEF0EC", ["CritterGullGrey"] = "#9AA6B0",
    };
    static readonly (string Name, AmbientLifeSet.Kind Kind, int Count, float Flee, float Speed, float Height, Vector2 Scale)[] CritterDefaults =
    {
        ("Critter_Squirrel", AmbientLifeSet.Kind.Darter, 10, 4f, 1.6f, 0f, new Vector2(1.3f, 1.7f)),
        ("Critter_Rabbit", AmbientLifeSet.Kind.Darter, 8, 5f, 1.8f, 0f, new Vector2(1.2f, 1.5f)),
        ("Critter_Bird", AmbientLifeSet.Kind.Flyer, 12, 5f, 1f, 0f, new Vector2(1.4f, 1.8f)),
        ("Critter_Fish", AmbientLifeSet.Kind.Swimmer, 14, 3f, 0.5f, 0f, new Vector2(1.5f, 2.2f)),     // At the biome's SwimHeight
        // The beach's: crabs scuttle along the groves and the sea, gulls sit on the open sand
        ("Critter_Crab", AmbientLifeSet.Kind.Darter, 14, 3.5f, 1.4f, 0f, new Vector2(1.4f, 1.9f)),
        ("Critter_Gull", AmbientLifeSet.Kind.Flyer, 10, 6f, 1.2f, 0f, new Vector2(1.3f, 1.6f)),
    };

    /// <summary>
    /// The biome's small animals from its Blender creatures (Models/Critters, ArtSource/Tools/pl_critters.py): a prefab
    /// each (no colliders) with Comic materials, and the AmbientLifeSet asset (same asset on rebuilds, so tuned counts and
    /// speeds stay; prefabs are refreshed). Null when the biome has none.
    /// </summary>
    static AmbientLifeSet BuildAmbientLife(BiomeTileSets.Biome biome, string folder)
    {
        string models = ModelsFolder(biome) + "/Critters";
        if (!File.Exists($"{models}/slots.txt")) return null;
        ConfigureImports(models);
        BiomeTileSets.EnsureFolder(folder + "/Critters");
        var shadow = BiomeTileSets.Hex(biome.EnvShadow);
        var slots = ReadSlots(models);
        var prefabs = new Dictionary<string, GameObject>();
        foreach (var (name, slotNames) in slots)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath($"{models}/{name}.fbx").OfType<Mesh>().First(m => m.name == name);
            var materials = slotNames.Select(slot =>
            {
                var material = BiomeTileSets.Comic(BiomeTileSets.ComicEnv, $"{folder}/Materials/{biome.Name}_{slot.Trim()}.mat",
                                                   BiomeTileSets.Hex(CritterColors.TryGetValue(slot.Trim(), out var hex) ? hex : "#808080"), shadow);
                material.SetFloat("_RimStrength", 0.6f);
                if (slot.Trim() == "CritterFish") { material.SetFloat("_OutlineWidth", 0f); material.SetFloat("_PatternStrength", 0f); }
                EditorUtility.SetDirty(material);
                return material;
            }).ToArray();
            var root = new GameObject(name);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            if (name.EndsWith("Fish")) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            prefabs[name] = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/Critters/{name}.prefab");
            Object.DestroyImmediate(root);
        }

        string path = $"{folder}/{biome.Name}AmbientLife.asset";
        var set = AssetDatabase.LoadAssetAtPath<AmbientLifeSet>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<AmbientLifeSet>();
            set.Creatures = CritterDefaults.Where(d => prefabs.ContainsKey(d.Name)).Select(d => new AmbientLifeSet.Creature
            {
                Prefab = prefabs[d.Name], Kind = d.Kind, Count = d.Count, FleeRadius = d.Flee, Speed = d.Speed, Scale = d.Scale,
                Height = d.Kind == AmbientLifeSet.Kind.Swimmer ? biome.SwimHeight : d.Height,
            }).ToArray();
            AssetDatabase.CreateAsset(set, path);
        }
        foreach (var creature in set.Creatures)
            if (creature.Prefab != null && prefabs.TryGetValue(creature.Prefab.name, out var prefab)) creature.Prefab = prefab;
        EditorUtility.SetDirty(set);
        return set;
    }

    // Sheets of mist (PerfectLoot/Mist) at different depths, each drifting its own way: parallax below the level
    static readonly (float Depth, float Opacity, float Scale, Vector2 Drift, float Lift)[] MistLayers =
    {
        (6f, 0.4f, 0.06f, new Vector2(0.7f, 0.3f), 1.9f),
        (18f, 0.5f, 0.035f, new Vector2(-0.4f, 0.5f), 1.6f),
        (40f, 0.65f, 0.02f, new Vector2(0.25f, -0.2f), 1.35f),
    };
    const float MistSize = 500f;   // Meters per sheet: well past the farthest silhouettes

    static GameObject SaveMist(BiomeTileSets.Biome biome, string folder)
    {
        var shader = Shader.Find("PerfectLoot/Mist");
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var root = new GameObject($"{biome.Name}_Mist");
        for (int i = 0; i < MistLayers.Length; i++)
        {
            var layer = MistLayers[i];
            string path = $"{folder}/Materials/{biome.Name}_Mist{i + 1}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetFloat("_Opacity", layer.Opacity);
            material.SetFloat("_Scale", layer.Scale);
            material.SetFloat("_Lift", layer.Lift);
            material.SetVector("_Drift", new Vector4(layer.Drift.x, layer.Drift.y, 0f, 0f));
            material.renderQueue = 2900 + MistLayers.Length - i;   // Deepest first
            EditorUtility.SetDirty(material);

            var sheet = new GameObject($"Mist{i + 1}");
            sheet.transform.SetParent(root.transform, false);
            sheet.transform.localPosition = new Vector3(0f, -layer.Depth, 0f);
            sheet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // The quad faces up
            sheet.transform.localScale = Vector3.one * MistSize;
            sheet.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/Backdrop/{biome.Name}_Mist.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    const float SeaSurface = -0.26f;    // The kit's ocean surface under the ground (pl_wfc_kit ocean_surface)
    // Meters under the level's ground of the sea plane: a hair over the ocean tiles' water, so where they overlap (the level's
    // outer ocean cells and the ring) the plane is the one sea surface
    const float SeaDepth = -SeaSurface - 0.02f;

    /// <summary>
    /// A beach biome's sea to the horizon, in the backdrop's Mist place (spawned once at the level's center): a big sheet of
    /// the ocean's material at the ocean tiles' water height, with a square hole of the biome's SeaOpening for the inside of the level
    /// (so it never shows through low ground): it covers the level's outer ocean cells (LevelDeformation.FlatEdge
    /// keeps them flat) and the whole ring, so the open sea is one sheet. Its UV.x (the water
    /// shader's meters from the shore) is far out everywhere, so it has no shore foam.
    /// </summary>
    static GameObject SaveSea(BiomeTileSets.Biome biome, string folder, Material ocean)
    {
        string meshPath = $"{folder}/Backdrop/{biome.Name}_Sea.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, meshPath);
        }
        // A square frame: the outer corners, then the hole's, both clockwise from above (south-west first)
        float half = MistSize / 2f, hole = biome.SeaOpening;
        var square = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) };
        mesh.Clear();
        mesh.name = biome.Name + "_Sea";
        mesh.vertices = square.Select(p => p * half).Concat(square.Select(p => p * hole)).ToArray();
        mesh.uv = Enumerable.Repeat(new Vector2(100f, 0f), 8).ToArray();
        mesh.uv2 = new Vector2[8];   // No current (the water shader's UV1 flow): without it the ripples raced along
        mesh.normals = Enumerable.Repeat(Vector3.up, 8).ToArray();
        mesh.triangles = Enumerable.Range(0, 4).SelectMany(i =>
        {
            int next = (i + 1) % 4;
            return new[] { i, next, 4 + next, i, 4 + next, 4 + i };
        }).ToArray();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        var root = new GameObject($"{biome.Name}_Sea");
        var plane = new GameObject("Sea");
        plane.transform.SetParent(root.transform, false);
        plane.transform.localPosition = new Vector3(0f, -SeaDepth, 0f);
        plane.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = plane.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = ocean;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/Backdrop/{biome.Name}_Sea.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Level geometry reads the meshes at bake time, so they stay readable; materials come from the slots
    static void ConfigureImports(string models)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { models }))
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (importer.isReadable && importer.materialImportMode == ModelImporterMaterialImportMode.None && !importer.importAnimation) continue;
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
        }
    }

    static GameObject SavePrefab(string name, string models, string tilesFolder, Dictionary<string, string[]> slots, Dictionary<string, Material> materials)
    {
        string fbx = $"{models}/{name}.fbx";
        var meshes = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().ToList();
        var visualMesh = meshes.FirstOrDefault(m => m.name == name) ?? throw new FileNotFoundException($"{fbx} has no mesh named {name}");

        var root = new GameObject(name);
        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = visualMesh;
        visual.AddComponent<MeshRenderer>().sharedMaterials = slots[name].Select(slot =>
            materials.TryGetValue(slot.Trim(), out var material) ? material : throw new KeyNotFoundException($"No material for slot {slot} of {name}")).ToArray();

        // Colliders by suffix (pl_wfc_kit.colliders): ground and water surfaces can be aimed at
        foreach (var mesh in meshes.Where(m => m != visualMesh))
        {
            string suffix = mesh.name.Substring(name.Length + 1);
            int layer = suffix.StartsWith("ColGround") ? GroundLayer : suffix.StartsWith("ColWater") ? WaterLayer : WallLayer;
            var go = new GameObject(suffix) { layer = layer };
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (suffix.StartsWith("ColGround") || suffix.StartsWith("ColWaterSurface")) go.AddComponent<GroundAuthoring>();
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{tilesFolder}/{name}.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    // The biome's materials (BiomeTileSets) for the kit's slots, plus the few the kit adds
    static Dictionary<string, Material> SlotMaterials(BiomeTileSets.Biome b, string folder)
    {
        var parts = BiomeTileSets.BuildMaterials(b, folder);
        string m = folder + "/Materials";
        var shadow = BiomeTileSets.Hex(b.EnvShadow);
        var floor = BiomeTileSets.Hex(b.Floor);
        var result = new Dictionary<string, Material>
        {
            // The kit models its slabs, so the floors are plain colors (a texture would draw a second grid of slabs)
            ["Floor"] = BiomeTileSets.Comic(BiomeTileSets.ComicFloor, $"{m}/{b.Name}_KitFloor.mat", floor, shadow),
            ["FloorAlt"] = BiomeTileSets.Comic(BiomeTileSets.ComicFloor, $"{m}/{b.Name}_KitFloorAlt.mat", BiomeTileSets.Hex(b.FloorAlt), shadow),
            ["Joint"] = BiomeTileSets.Comic(BiomeTileSets.ComicEnv, $"{m}/{b.Name}_Joint.mat", BiomeTileSets.Hex(b.FloorGap), shadow),
            // Paving: the floor's color, lighter
            ["Path"] = BiomeTileSets.Comic(BiomeTileSets.ComicFloor, $"{m}/{b.Name}_Path.mat", floor * 1.3f, shadow),
            // Moss, ash, snow or runes: the floor's color pulled a little toward the accent
            ["Overgrowth"] = BiomeTileSets.Comic(BiomeTileSets.ComicEnv, $"{m}/{b.Name}_Overgrowth.mat",
                                                 Color.Lerp(floor, BiomeTileSets.Hex(b.Accent), 0.22f) * 1.1f, shadow),
            ["Accent"] = parts[BiomeTileGenerator.Part.Accent],
            ["Cliff"] = parts[BiomeTileGenerator.Part.Rock],
            // Rock walls share the cliffs' color: a near-black side made the background rock look like floating plates
            ["WallSide"] = parts[BiomeTileGenerator.Part.Rock],
            ["WallTop"] = parts[BiomeTileGenerator.Part.WallTop],
            ["WallDark"] = parts[BiomeTileGenerator.Part.Bank],
            ["Bank"] = parts[BiomeTileGenerator.Part.Bank],
            ["Chasm"] = parts[BiomeTileGenerator.Part.Chasm],
            ["Liquid"] = parts[BiomeTileGenerator.Part.Liquid],
            ["Glow"] = parts[BiomeTileGenerator.Part.Glow],
            ["Bridge"] = BiomeTileSets.Comic(BiomeTileSets.ComicEnv, $"{m}/{b.Name}_Bridge.mat", BiomeTileSets.Hex("#5E4636"), shadow),
            ["Spire"] = BiomeTileSets.Comic(BiomeTileSets.ComicEnv, $"{m}/{b.Name}_Spire.mat", BiomeTileSets.Hex(b.Rock) * 0.7f, shadow),
        };

        // A forest kit's own slots (only for biomes that set their colors). Ground-like ones use the floor template;
        // canopies and bushes sway in the wind (PL_Comic's _SwayAmount, meters).
        void Slot(string slot, string hex, bool ground = false, float sway = 0f, float bendHeight = 0f)
        {
            if (hex == null) return;
            var material = BiomeTileSets.Comic(ground ? BiomeTileSets.ComicFloor : BiomeTileSets.ComicEnv, $"{m}/{b.Name}_{slot}.mat",
                                               BiomeTileSets.Hex(hex), shadow);
            material.SetFloat("_SwayAmount", sway);
            material.SetFloat("_SwaySpeed", sway > 0f ? 1.1f : 1f);
            // Low foliage leans out of the way of players and skills (PL_Foliage.hlsl), fully at its top
            material.SetFloat("_Bend", bendHeight > 0f ? 1f : 0f);
            if (bendHeight > 0f) material.SetFloat("_BendHeight", bendHeight);
            result[slot] = material;
        }
        Slot("Path", b.Path, ground: true);
        Slot("Overgrowth", b.Meadow, ground: true);
        Slot("Bridge", b.Bridge);
        Slot("Flower", b.Flower);
        Slot("Trunk", b.Trunk);
        Slot("Birch", b.Birch);
        Slot("Canopy", b.Canopy, sway: 0.12f);
        Slot("CanopyLight", b.CanopyLight, sway: 0.14f);
        Slot("CanopyWarm", b.CanopyWarm, sway: 0.12f);
        Slot("Bush", b.Bush, sway: 0.05f, bendHeight: 1f);
        Slot("Undergrowth", b.Undergrowth, ground: true);
        Slot("Rope", b.Rope);
        // A beach kit's open sea: the shallows' water in the sea's colors (its UV.x is meters from the shore too, so it foams there)
        if (b.OceanDeep != null)
        {
            string path = $"{m}/{b.Name}_Ocean.mat";
            var ocean = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (ocean == null)
            {
                ocean = new Material(result["Liquid"]);
                AssetDatabase.CreateAsset(ocean, path);
            }
            ocean.CopyPropertiesFromMaterial(result["Liquid"]);
            ocean.SetColor("_DeepColor", BiomeTileSets.Hex(b.OceanDeep));
            ocean.SetColor("_ShallowColor", BiomeTileSets.Hex(b.OceanShallow));
            ocean.SetFloat("_FlowSpeed", 0.08f);     // Its ripples barely drift: over a whole sea a drift reads as the sea sliding by
            result["Ocean"] = ocean;
        }
        // A forest kit's grass tufts are FloorAlt: they bend too (only small pieces do, so its skirts stay put)
        result["FloorAlt"].SetFloat("_Bend", b.Bush != null ? 1f : 0f);
        result["FloorAlt"].SetFloat("_BendHeight", 0.3f);
        foreach (var material in result.Values) EditorUtility.SetDirty(material);
        return result;
    }

    // Gizmo colors of the level preview, by what the connection is
    static Color ConnectionColor(KitCorner c)
    {
        var color = c.name.Replace("High", "") switch
        {
            "Floor" => new Color(0.45f, 0.75f, 0.35f),
            "Path" => new Color(0.8f, 0.75f, 0.5f),
            "Overgrowth" => new Color(0.3f, 0.6f, 0.5f),
            "Rock" => new Color(0.42f, 0.42f, 0.48f),
            "Drop" => new Color(0.1f, 0.12f, 0.18f),
            "Liquid" => new Color(0.2f, 0.5f, 0.95f),
            "Bridge" => new Color(0.6f, 0.4f, 0.25f),
            "Ocean" => new Color(0.08f, 0.25f, 0.55f),
            _ => Color.magenta,
        };
        return c.height > 0f ? Color.Lerp(color, Color.white, 0.35f) : color;
    }
}
