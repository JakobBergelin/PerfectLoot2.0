using System.Collections.Generic;
using System.Linq;
using Enemies;
using LevelGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the test range into TestArena's subscene: one TestRange object, rebuilt from scratch each time, plus the
/// layout's forced plain floor, water pool and spawners. Everything is made from boxes and painted textures in code, so
/// change it here and run Tools/Level/Build Test Range again. Units walk on Ground colliders (50° max, 0.4 m steps).
///
/// Map (meters, the player starts at (32.5, 12.5) facing +z; the grid's cells are 5 m):
///   Lane, ahead of the start: a line every meter to 30 m, numbered every 5 m, a dummy at 5, 10, 15 and 20 m, a group of
///   dummies at 30 m, rings at 2, 4, 6 and 8 m around the start. A patrolling dummy crosses the lane at 25 m, through a
///   fire floor that burns enemies.
///   Left: ramps of 15-60° up onto a 1.2 m walkway with an open back edge, steps of 20 cm to 1 m, a 2 m high knockback
///   platform with drops on every side, a water pool (cathedral water tiles) behind it.
///   Right: corridors 1-3 m wide, a lava strip that burns players, a scale wall (1 m squares) and a colour board,
///   walls at 30°, 45° and 60°.
///   Back: a boss pad in the far right corner, a ring to fight big enemies in.
/// The dummies are the only placed enemies: the rest come from the test panel (TestArenaHUD, added to TestArena's own
/// scene), which can spawn any enemy as the arena bakes all of their prefabs (TestArenaEnemyPrefabs).
/// </summary>
public static class TestRangeBuilder
{
    const string Folder = "Assets/Data/Level/TestRange";
    const string SubScenePath = "Assets/Scenes/TestArena/Entities.unity";
    const string ScenePath = "Assets/Scenes/TestArena.unity";
    const string PanelSettingsPath = "Assets/UI/PanelSettings.asset";
    const string PanelUxmlPath = "Assets/UI/TestArena/TestArena.uxml";
    const string StoneSource = "Assets/ArtStyleTest/Materials/ComicCathedral/CT_Stone.mat";
    const int GroundLayer = 6, WallLayer = 7;
    const float Cell = 5f;
    const float FloorTop = 0.045f;     // The cathedral floor tiles' slabs reach 4 cm above the ground collider: marks lie on top
    static readonly Vector3 Start = new Vector3(32.5f, 0f, 12.5f);

    static Transform _root;
    static Material _block, _wall, _mark, _markMajor, _label, _lava, _fire, _board, _colors, _pad;
    static Mesh _container;
    static readonly Dictionary<string, Rect> LabelUv = new Dictionary<string, Rect>();

    [MenuItem("Tools/Level/Build Test Range")]
    public static void Build()
    {
        EnsureFolder(Folder);
        BuildMaterials();

        var scene = SceneManager.GetSceneByPath(SubScenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(SubScenePath, OpenSceneMode.Additive);
        foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "TestRange")) Object.DestroyImmediate(old);
        var root = new GameObject("TestRange");
        SceneManager.MoveGameObjectToScene(root, scene);
        _root = root.transform;

        Lane();
        SlopeCourse();
        Measuring();
        Hazards();
        BossPad();

        var layout = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<LevelLayoutAuthoring>()).FirstOrDefault(l => l != null);
        if (layout != null) Layout(layout);
        else Debug.LogError("TestRangeBuilder: no LevelLayoutAuthoring in the TestArena subscene.");
        var enemies = AllEnemies();
        EnemyPrefabs(scene, enemies);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
        Panel(enemies);
        Debug.Log("Test range built into TestArena.");
    }

    // ---------- the areas ----------

    // Lines every meter to 30 m (bolder and numbered every 5 m), rings around the start, dummies come from the layout
    static void Lane()
    {
        var lane = Group("Lane");
        for (int d = 1; d <= 30; d++)
        {
            bool major = d % 5 == 0;
            Flat(lane, $"Line{d}", Start + new Vector3(0f, 0f, d), new Vector2(major ? 4f : 2f, major ? 0.12f : 0.06f), major ? _markMajor : _mark);
            if (major) Label(lane, $"{d}M", Start + new Vector3(3.2f, 0f, d), 0.6f);
        }
        foreach (int r in new[] { 2, 4, 6, 8 })
        {
            Ring(lane, $"Ring{r}", Start, r, 0.07f, _markMajor);
            Label(lane, $"{r}M", Start + new Vector3(r * 0.71f + 0.5f, 0f, -r * 0.71f - 0.3f), 0.45f);
        }
        // The patrolling dummy crosses the lane at 25 m, through the fire floor (Hazards)
        var patrol = new GameObject("PatrolDummy").AddComponent<PatrolDummyAuthoring>();
        patrol.transform.SetParent(lane, false);
        patrol.transform.position = new Vector3(22f, 0f, Start.z + 25f);
        patrol.Definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Data/Enemies/Dummy.asset");
        patrol.Offset = new Vector3(18f, 0f, 0f);
        patrol.Speed = 3f;
        Label(lane, "PATROL", new Vector3(22f, 0f, Start.z + 23.3f), 0.5f);
        Label(lane, "DUMMIES", Start + new Vector3(3.2f, 0f, 31.5f), 0.5f);
    }

    // Ramps up onto a walkway with an open back edge, steps, and the knockback platform
    static void SlopeCourse()
    {
        var course = Group("SlopeCourse");
        const float height = 1.2f, walkwayFront = 24f, walkwayDepth = 3f;
        int[] angles = { 15, 30, 45, 50, 55, 60 };
        for (int i = 0; i < angles.Length; i++)
        {
            float x = 5f + i * 4f;
            Ramp(course, $"Ramp{angles[i]}", new Vector3(x, 0f, walkwayFront), 2f, height, angles[i]);
            Label(course, $"{angles[i]}°", new Vector3(x, 0f, 18.2f), 0.55f);
        }
        Block(course, "Walkway", new Vector3(15f, height / 2f, walkwayFront + walkwayDepth / 2f), new Vector3(24f, height, walkwayDepth), _block, GroundLayer);
        Label(course, "SLOPES", new Vector3(15f, 0f, 16.8f), 0.6f);

        float[] steps = { 0.2f, 0.4f, 0.6f, 1f };
        string[] names = { "20CM", "40CM", "60CM", "1M" };
        for (int i = 0; i < steps.Length; i++)
        {
            float x = 6f + i * 4f;
            Block(course, $"Step{names[i]}", new Vector3(x, steps[i] / 2f, 32f), new Vector3(2f, steps[i], 2f), _block, GroundLayer);
            Label(course, names[i], new Vector3(x, 0f, 30.2f), 0.45f);
        }
        Label(course, "STEPS", new Vector3(12f, 0f, 29.2f), 0.5f);

        // 8 x 8 m, 2 m up, drops on every side but the ramp's
        Block(course, "KnockbackPlatform", new Vector3(8f, 1f, 44f), new Vector3(8f, 2f, 8f), _block, GroundLayer);
        Ramp(course, "PlatformRamp", new Vector3(8f, 0f, 40f), 2f, 2f, 25f);
        Label(course, "KNOCKBACK", new Vector3(8f, 2.02f, 46.5f), 0.55f);
        Label(course, "WATER", new Vector3(10f, 0f, 49f), 0.5f);
    }

    // Corridors, the scale wall with the colour board, and angled walls
    static void Measuring()
    {
        var measure = Group("Measuring");
        float[] widths = { 1f, 1.5f, 2f, 3f };
        string[] names = { "1M", "1.5M", "2M", "3M" };
        const float thick = 0.3f, length = 8f, height = 2.5f, z = 18f;
        float x = 42f;
        Block(measure, "CorridorWall0", new Vector3(x + thick / 2f, height / 2f, z), new Vector3(thick, height, length), _wall, WallLayer);
        for (int i = 0; i < widths.Length; i++)
        {
            float middle = x + thick + widths[i] / 2f;
            Label(measure, names[i], new Vector3(middle, 0f, z - length / 2f - 1f), 0.4f);
            x += thick + widths[i];
            Block(measure, $"CorridorWall{i + 1}", new Vector3(x + thick / 2f, height / 2f, z), new Vector3(thick, height, length), _wall, WallLayer);
        }
        Label(measure, "CORRIDORS", new Vector3(46.5f, 0f, 12.2f), 0.5f);

        // 6 x 4 m, 1 m squares, facing the camera
        Block(measure, "ScaleWall", new Vector3(44f, 2f, 30.2f), new Vector3(6.2f, 4f, 0.3f), _wall, WallLayer);
        Board(measure, "ScaleBoard", new Vector3(44f, 2f, 30.03f), new Vector2(6f, 4f), _board);
        Block(measure, "ColourWall", new Vector3(51.5f, 1.25f, 30.2f), new Vector3(4.2f, 2.5f, 0.3f), _wall, WallLayer);
        Board(measure, "ColourBoard", new Vector3(51.5f, 1.25f, 30.03f), new Vector2(4f, 2.5f), _colors);

        int[] angles = { 30, 45, 60 };
        for (int i = 0; i < angles.Length; i++)
        {
            var wall = Block(measure, $"AngledWall{angles[i]}", new Vector3(45f + i * 6.5f, 1f, 40f), new Vector3(5f, 2f, 0.3f), _wall, WallLayer);
            wall.transform.rotation = Quaternion.Euler(0f, -angles[i], 0f);
            Label(measure, $"{angles[i]}°", new Vector3(45f + i * 6.5f, 0f, 36.2f), 0.5f);
        }
    }

    // Lava that burns players (right of the corridors) and a fire floor that burns enemies (on the patrol's way)
    static void Hazards()
    {
        var hazards = Group("Hazards");
        Strip(hazards, "Lava", new Vector3(58.5f, 0f, 18f), new Vector2(3f, 8f), _lava, DamageType.Fire, 4f, true);
        Label(hazards, "LAVA", new Vector3(58.5f, 0f, 12.8f), 0.5f);
        Label(hazards, "PLAYERS", new Vector3(58.5f, 0f, 12.1f), 0.35f);
        Strip(hazards, "FireFloor", new Vector3(26f, 0f, Start.z + 25f), new Vector2(3f, 3f), _fire, DamageType.Fire, 15f, false);
        Label(hazards, "FIRE", new Vector3(26f, 0f, Start.z + 22.6f), 0.45f);
        Label(hazards, "ENEMIES", new Vector3(26f, 0f, Start.z + 22f), 0.35f);
    }

    static void BossPad()
    {
        var pad = Group("BossPad");
        var center = CellCenter(new Vector2Int(11, 11));
        Ring(pad, "Pad", center, 4f, 0.25f, _pad);
        Ring(pad, "Trigger", center, 7f, 0.07f, _mark);
        Label(pad, "BOSS", center + new Vector3(0f, 0f, -5.2f), 0.6f);
    }

    // The tiles under the range are plain floor, a water pool behind the platform, and the spawners: single dummies on
    // the lane and a group of dummies at 30 m
    static void Layout(LevelLayoutAuthoring layout)
    {
        Undo.RecordObject(layout, "Build Test Range");
        layout.ForcedTiles.Clear();
        for (int x = 1; x <= 11; x++)
            for (int y = 1; y <= 8; y++)
                layout.ForcedTiles.Add(new LevelLayoutAuthoring.ForcedTile { Cell = new Vector2Int(x, y), Tile = 0 });
        // The boss pad's corner too
        for (int x = 10; x <= 11; x++)
            for (int y = 10; y <= 11; y++)
                layout.ForcedTiles.Add(new LevelLayoutAuthoring.ForcedTile { Cell = new Vector2Int(x, y), Tile = 0 });
        // The water pool: its corners painted as water (the arena's inside corners are painted walkable), the tiles solved to fit
        for (int x = 1; x <= 3; x++)
            for (int y = 10; y <= 12; y++)
                layout.SetCornerRule(x, y, WfcCornerRule.Water);

        // Only the dummies are placed; every other enemy comes from the test panel (TestArenaHUD)
        var dummy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Data/Enemies/Dummy.asset");
        layout.EnemySpawners.Clear();
        for (int i = 1; i <= 4; i++) layout.EnemySpawners.Add(Spawner(new Vector2Int(6, 2 + i), 35f, 0f, dummy, 1));
        layout.EnemySpawners.Add(Spawner(new Vector2Int(6, 8), 35f, 2.5f, dummy, 5));
        EditorUtility.SetDirty(layout);
    }

    // Every enemy's prefab baked into the arena, so the panel can spawn any of them (the core list doesn't have them all)
    static void EnemyPrefabs(Scene scene, List<EnemyDefinition> enemies)
    {
        var holder = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "TestArenaEnemyPrefabs") ?? new GameObject("TestArenaEnemyPrefabs");
        if (holder.scene != scene) SceneManager.MoveGameObjectToScene(holder, scene);
        var prefabs = holder.GetComponent<EnemyPrefabsAuthoring>();
        if (prefabs == null) prefabs = holder.AddComponent<EnemyPrefabsAuthoring>();
        prefabs.Definitions = enemies.Where(e => e.Prefab != null).ToList();
        EditorUtility.SetDirty(prefabs);
    }

    // The test panel, in TestArena's own scene so it shows nowhere else
    static void Panel(List<EnemyDefinition> enemies)
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded)
        {
            Debug.LogWarning($"TestRangeBuilder: open {ScenePath} to add the test panel.");
            return;
        }
        var panel = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "TestArenaPanel");
        if (panel == null)
        {
            panel = new GameObject("TestArenaPanel");
            SceneManager.MoveGameObjectToScene(panel, scene);
        }
        var hud = panel.GetComponent<TestArenaHUD>();
        if (hud == null) hud = panel.AddComponent<TestArenaHUD>();      // Adds the PanelRenderer
        hud.Enemies = enemies;
        var renderer = new SerializedObject(panel.GetComponent<UnityEngine.UIElements.PanelRenderer>());
        renderer.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelSettingsPath);
        renderer.FindProperty("sourceAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(PanelUxmlPath);
        renderer.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static List<EnemyDefinition> AllEnemies() => AssetDatabase.FindAssets("t:EnemyDefinition", new[] { "Assets/Data/Enemies" })
        .Select(g => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(g)))
        .Where(e => e != null).OrderBy(e => e.DisplayName).ToList();

    static LevelLayoutAuthoring.SpawnerMarker Spawner(Vector2Int cell, float trigger, float radius, EnemyDefinition definition, int count) => new LevelLayoutAuthoring.SpawnerMarker
    {
        Cell = cell, TriggerRadius = trigger, SpawnRadius = radius,
        Group = new List<EnemySpawner.Entry> { new EnemySpawner.Entry { Definition = definition, Count = count } },
    };

    static Vector3 CellCenter(Vector2Int cell) => new Vector3((cell.x + 0.5f) * Cell, 0f, (cell.y + 0.5f) * Cell);

    // ---------- pieces ----------

    static Transform Group(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root, false);
        return go.transform;
    }

    static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material material, int layer)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (layer == GroundLayer) go.AddComponent<GroundAuthoring>();
        return go;
    }

    // A ramp rising along +z to height, its top edge at top (the floor point straight below it)
    static void Ramp(Transform parent, string name, Vector3 top, float width, float height, float angle)
    {
        const float thick = 0.4f;
        float radians = angle * Mathf.Deg2Rad;
        float length = height / Mathf.Sin(radians);
        var rotation = Quaternion.Euler(-angle, 0f, 0f);
        var surfaceMiddle = top + new Vector3(0f, height / 2f, -height / Mathf.Tan(radians) / 2f);
        var go = Block(parent, name, surfaceMiddle - rotation * Vector3.up * (thick / 2f), new Vector3(width, thick, length), _block, GroundLayer);
        go.transform.rotation = rotation;
    }

    // A flat mark on the floor, without a collider
    static void Flat(Transform parent, string name, Vector3 center, Vector2 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        go.transform.SetParent(parent, false);
        go.transform.position = center + new Vector3(0f, FloorTop + 0.01f, 0f);
        go.transform.localScale = new Vector3(size.x, 0.02f, size.y);
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static void Ring(Transform parent, string name, Vector3 center, float radius, float width, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center + new Vector3(0f, FloorTop + 0.025f, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = RingMesh($"TR_Ring_{radius:0.##}_{width:0.##}", radius, width);
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    // A painted label lying on the floor (or on top of something at center.y), reading toward +z
    static void Label(Transform parent, string text, Vector3 center, float height)
    {
        var uv = LabelUv[text];
        float width = height * uv.width / uv.height * LabelAtlasAspect;
        var go = new GameObject($"Label {text}");
        go.transform.SetParent(parent, false);
        go.transform.position = center + new Vector3(0f, FloorTop + 0.03f, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = QuadMesh($"TR_Label_{text}_{height:0.##}", width, height, uv, flat: true);
        go.AddComponent<MeshRenderer>().sharedMaterial = _label;
    }

    // An upright painted board facing -z (the camera)
    static void Board(Transform parent, string name, Vector3 center, Vector2 size, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.AddComponent<MeshFilter>().sharedMesh = QuadMesh($"TR_{name}", size.x, size.y, new Rect(0f, 0f, 1f, 1f), flat: false);
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    // A glowing strip with permanent hazards along it (TestHazardAuthoring), each covering about 2 m
    static void Strip(Transform parent, string name, Vector3 center, Vector2 size, Material material, DamageType type, float dps, bool hitsPlayers)
    {
        var strip = new GameObject(name).transform;
        strip.SetParent(parent, false);
        Flat(strip, "Surface", center, size, material);
        int count = Mathf.Max(1, Mathf.CeilToInt(size.y / 2f));
        for (int i = 0; i < count; i++)
        {
            var hazard = new GameObject($"Hazard{i}").AddComponent<TestHazardAuthoring>();
            hazard.transform.SetParent(strip, false);
            hazard.transform.position = center + new Vector3(0f, 0f, -size.y / 2f + (i + 0.5f) * size.y / count);
            hazard.Type = type;
            hazard.DamagePerSecond = dps;
            hazard.Radius = Mathf.Max(size.x, size.y / count) * 0.6f;
            hazard.HitsPlayers = hitsPlayers;
        }
    }

    // ---------- meshes ----------

    static Mesh Container()
    {
        if (_container != null) return _container;
        string path = $"{Folder}/TR_Meshes.asset";
        _container = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (_container == null)
        {
            _container = new Mesh { name = "TR_Meshes" };
            AssetDatabase.CreateAsset(_container, path);
        }
        return _container;
    }

    // Kept in TR_Meshes.asset, replaced when built again
    static Mesh Stored(string name, System.Action<Mesh> fill)
    {
        var container = Container();
        var mesh = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(container)).OfType<Mesh>().FirstOrDefault(m => m.name == name && m != container);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            AssetDatabase.AddObjectToAsset(mesh, container);
        }
        mesh.Clear();
        fill(mesh);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static Mesh RingMesh(string name, float radius, float width) => Stored(name, mesh =>
    {
        const int segments = 96;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var direction = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            vertices.Add(direction * (radius - width / 2f));
            vertices.Add(direction * (radius + width / 2f));
            if (i == segments) continue;
            int v = i * 2;
            triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
        }
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.SetNormals(vertices.Select(_ => Vector3.up).ToList());
    });

    static Mesh QuadMesh(string name, float width, float height, Rect uv, bool flat) => Stored(name, mesh =>
    {
        float w = width / 2f, h = height / 2f;
        mesh.SetVertices(flat
            ? new List<Vector3> { new Vector3(-w, 0f, -h), new Vector3(w, 0f, -h), new Vector3(w, 0f, h), new Vector3(-w, 0f, h) }
            : new List<Vector3> { new Vector3(-w, -h, 0f), new Vector3(w, -h, 0f), new Vector3(w, h, 0f), new Vector3(-w, h, 0f) });
        mesh.SetUVs(0, new List<Vector2> { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) });
        mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        mesh.SetNormals(Enumerable.Repeat(flat ? Vector3.up : Vector3.back, 4).ToList());
    });

    // ---------- materials and painted textures ----------

    static void BuildMaterials()
    {
        _block = MakeMaterial("TR_Block", "#7A7490", rim: 0.25f);
        _wall = MakeMaterial("TR_Wall", "#5A5468", rim: 0.2f);
        _mark = MakeMaterial("TR_Mark", "#9A93A8", flat: true);
        _markMajor = MakeMaterial("TR_MarkMajor", "#4FD6C8", flat: true);   // Teal: a free accent, no trait owns it
        _pad = MakeMaterial("TR_Pad", "#C8447E", flat: true);               // Rose: free accent
        _lava = MakeMaterial("TR_Lava", "#FF5418", flat: true, glow: "#FF4A1C");
        _fire = MakeMaterial("TR_Fire", "#FF8A2A", flat: true, glow: "#FF7A1A");
        _label = MakeMaterial("TR_Label", "#FFFFFF", flat: true, texture: LabelAtlas());
        _board = MakeMaterial("TR_ScaleBoard", "#FFFFFF", flat: true, texture: ScaleTexture());
        _colors = MakeMaterial("TR_ColourBoard", "#FFFFFF", flat: true, texture: ColourTexture());
    }

    // A PL_Comic copy of the cathedral stone; flat ones (marks, labels, boards) have no hatching or outline
    static Material MakeMaterial(string name, string color, float rim = 0.2f, bool flat = false, string glow = null, Texture2D texture = null)
    {
        string path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(StoneSource));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", Hex(color));
        material.SetTexture("_BaseMap", texture);
        material.SetFloat("_RimStrength", flat ? 0f : rim);
        if (flat)
        {
            material.SetFloat("_PatternStrength", 0f);
            material.SetFloat("_OutlineWidth", 0f);
        }
        material.SetTexture("_EmissionMap", glow != null ? Texture2D.whiteTexture : null);
        material.SetColor("_EmissionColor", glow != null ? Hex(glow) * 2.2f : Color.black);
        material.SetFloat("_EmissionPulse", glow != null ? 0.3f : 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static readonly string[] Labels =
    {
        "5M", "10M", "15M", "20M", "25M", "30M", "2M", "4M", "6M", "8M", "PATROL", "DUMMIES",
        "15°", "30°", "45°", "50°", "55°", "60°", "SLOPES", "20CM", "40CM", "60CM", "1M", "STEPS", "KNOCKBACK", "WATER",
        "1.5M", "3M", "CORRIDORS", "LAVA", "PLAYERS", "FIRE", "ENEMIES", "BOSS",
    };
    const int Pixel = 6, Pad = 8;     // Texels per font pixel, border around each label
    const int AtlasWidth = 1024;
    static float LabelAtlasAspect = 1f;

    // Every label in one texture: light text on a dark plate, packed in rows
    static Texture2D LabelAtlas()
    {
        int rowHeight = 7 * Pixel + Pad * 2;
        var sizes = Labels.Distinct().Select(t => (Text: t, Width: TextWidth(t) * Pixel + Pad * 2)).ToList();
        var places = new List<(string Text, int X, int Y, int Width)>();
        int x = 0, y = 0;
        foreach (var (text, width) in sizes)
        {
            if (x + width > AtlasWidth) { x = 0; y += rowHeight + 2; }
            places.Add((text, x, y, width));
            x += width + 2;
        }
        int height = Mathf.NextPowerOfTwo(y + rowHeight);
        var pixels = Enumerable.Repeat(Hex("#120C16"), AtlasWidth * height).ToArray();
        LabelUv.Clear();
        foreach (var (text, px, py, width) in places)
        {
            Fill(pixels, AtlasWidth, px, py, width, rowHeight, Hex("#2A2433"));
            Write(pixels, AtlasWidth, text, px + Pad, py + Pad, Pixel, Hex("#F2E6DA"));
            LabelUv[text] = new Rect((float)px / AtlasWidth, (float)py / height, (float)width / AtlasWidth, (float)rowHeight / height);
        }
        LabelAtlasAspect = (float)AtlasWidth / height;
        return SaveTexture("TR_Labels", AtlasWidth, height, pixels);
    }

    // 6 x 4 m at 64 texels per meter: a line every meter, heights up the left edge, meters along the bottom
    static Texture2D ScaleTexture()
    {
        const int perMeter = 64, width = 6 * perMeter, height = 4 * perMeter;
        var pixels = Enumerable.Repeat(Hex("#2A2433"), width * height).ToArray();
        var line = Hex("#9A93A8");
        for (int m = 0; m <= 6; m++) Fill(pixels, width, Mathf.Min(m * perMeter, width - 2), 0, 2, height, line);
        for (int m = 0; m <= 4; m++) Fill(pixels, width, 0, Mathf.Min(m * perMeter, height - 2), width, 2, line);
        for (int m = 1; m <= 3; m++) Write(pixels, width, $"{m}M", 5, m * perMeter + 4, 3, Hex("#4FD6C8"));
        for (int m = 1; m <= 5; m++) Write(pixels, width, $"{m}", m * perMeter + 4, 4, 3, Hex("#F2E6DA"));
        return SaveTexture("TR_ScaleBoard", width, height, pixels);
    }

    // Trait colours, free accents and a grey scale (Assets/ArtStyleTest/CLAUDE.md), lit like everything else
    static Texture2D ColourTexture()
    {
        const int width = 256, height = 160;
        var pixels = Enumerable.Repeat(Hex("#120C16"), width * height).ToArray();
        string[] traits = { "#FF8A2A", "#BFF3FF", "#9CFF4A", "#C9A2FF", "#FFE08A", "#E9F1FA" };
        string[] others = { "#A8AEBA", "#FF6A10", "#C8447E", "#4FD6C8", "#B83A54", "#2A4A9E" };
        Swatches(pixels, width, traits, 104);
        Swatches(pixels, width, others, 56);
        for (int i = 0; i < 8; i++)
        {
            float v = i / 7f;
            Fill(pixels, width, 8 + i * 30, 8, 28, 40, new Color(v, v, v));
        }
        return SaveTexture("TR_ColourBoard", width, height, pixels);
    }

    static void Swatches(Color[] pixels, int width, string[] colors, int y)
    {
        for (int i = 0; i < colors.Length; i++) Fill(pixels, width, 8 + i * 40, y, 36, 44, Hex(colors[i]));
    }

    static Texture2D SaveTexture(string name, int width, int height, Color[] pixels)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        texture.Apply();
        string path = $"{Folder}/{name}.png";
        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Fill(Color[] pixels, int width, int x, int y, int w, int h, Color color)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                if (i >= 0 && i < width && j >= 0 && j * width + i < pixels.Length) pixels[j * width + i] = color;
    }

    // ---------- a 5 x 7 block font ----------

    static int TextWidth(string text) => text.Length * 6 - 1;

    static void Write(Color[] pixels, int width, string text, int x, int y, int scale, Color color)
    {
        foreach (char c in text)
        {
            if (Font.TryGetValue(c, out var rows))
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                        if (rows[row][col] == '#') Fill(pixels, width, x + col * scale, y + (6 - row) * scale, scale, scale, color);
            x += 6 * scale;
        }
    }

    static readonly Dictionary<char, string[]> Font = new Dictionary<char, string[]>
    {
        ['0'] = new[] { " ### ", "#   #", "#  ##", "# # #", "##  #", "#   #", " ### " },
        ['1'] = new[] { "  #  ", " ##  ", "  #  ", "  #  ", "  #  ", "  #  ", " ### " },
        ['2'] = new[] { " ### ", "#   #", "    #", "   # ", "  #  ", " #   ", "#####" },
        ['3'] = new[] { "#####", "   # ", "  #  ", "   # ", "    #", "#   #", " ### " },
        ['4'] = new[] { "   # ", "  ## ", " # # ", "#  # ", "#####", "   # ", "   # " },
        ['5'] = new[] { "#####", "#    ", "#### ", "    #", "    #", "#   #", " ### " },
        ['6'] = new[] { "  ## ", " #   ", "#    ", "#### ", "#   #", "#   #", " ### " },
        ['7'] = new[] { "#####", "    #", "   # ", "  #  ", " #   ", " #   ", " #   " },
        ['8'] = new[] { " ### ", "#   #", "#   #", " ### ", "#   #", "#   #", " ### " },
        ['9'] = new[] { " ### ", "#   #", "#   #", " ####", "    #", "   # ", " ##  " },
        ['A'] = new[] { " ### ", "#   #", "#   #", "#####", "#   #", "#   #", "#   #" },
        ['B'] = new[] { "#### ", "#   #", "#   #", "#### ", "#   #", "#   #", "#### " },
        ['C'] = new[] { " ### ", "#   #", "#    ", "#    ", "#    ", "#   #", " ### " },
        ['D'] = new[] { "#### ", "#   #", "#   #", "#   #", "#   #", "#   #", "#### " },
        ['E'] = new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#####" },
        ['F'] = new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#    " },
        ['I'] = new[] { " ### ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", " ### " },
        ['K'] = new[] { "#   #", "#  # ", "# #  ", "##   ", "# #  ", "#  # ", "#   #" },
        ['L'] = new[] { "#    ", "#    ", "#    ", "#    ", "#    ", "#    ", "#####" },
        ['M'] = new[] { "#   #", "## ##", "# # #", "# # #", "#   #", "#   #", "#   #" },
        ['N'] = new[] { "#   #", "##  #", "# # #", "#  ##", "#   #", "#   #", "#   #" },
        ['O'] = new[] { " ### ", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " },
        ['P'] = new[] { "#### ", "#   #", "#   #", "#### ", "#    ", "#    ", "#    " },
        ['R'] = new[] { "#### ", "#   #", "#   #", "#### ", "# #  ", "#  # ", "#   #" },
        ['S'] = new[] { " ####", "#    ", "#    ", " ### ", "    #", "    #", "#### " },
        ['T'] = new[] { "#####", "  #  ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " },
        ['U'] = new[] { "#   #", "#   #", "#   #", "#   #", "#   #", "#   #", " ### " },
        ['V'] = new[] { "#   #", "#   #", "#   #", "#   #", "#   #", " # # ", "  #  " },
        ['W'] = new[] { "#   #", "#   #", "#   #", "# # #", "# # #", "## ##", "#   #" },
        ['Y'] = new[] { "#   #", "#   #", " # # ", "  #  ", "  #  ", "  #  ", "  #  " },
        ['°'] = new[] { " ##  ", "#  # ", "#  # ", " ##  ", "     ", "     ", "     " },
        ['.'] = new[] { "     ", "     ", "     ", "     ", "     ", " ##  ", " ##  " },
        ['-'] = new[] { "     ", "     ", "     ", "#####", "     ", "     ", "     " },
        [' '] = new[] { "     ", "     ", "     ", "     ", "     ", "     ", "     " },
    };

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var color);
        return color;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
