using System.Collections.Generic;
using System.Linq;
using Enemies;
using LevelGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds Tidewrack Dunes, the second dungeon: a sand beach ringed by the ocean. Its DungeonDefinition (kill 65% of the
/// enemies, Brightwater Hollow's loot), a placement set of dense mixed groups (Slime, Spitcap, Tank Turtle, Sand Worm) and
/// the level on Scenes/TidewrackDunes (a copy of Brightwater Hollow's scene the first time; the biome comes from
/// BiomeTileSets). The solver makes a new layout every run. The ocean is painted along the level's edge, so it's the
/// Not Walkable border players can't cross. Also adds a portal in the Hub and the scene to the build. Safe to run again.
/// </summary>
public static class TidewrackDunesSetup
{
    const string ScenePath = "Assets/Scenes/TidewrackDunes.unity";
    const string SubscenePath = "Assets/Scenes/TidewrackDunes/Entities.unity";
    const string TemplateScene = "Assets/Scenes/BrightwaterHollow.unity";
    const string TemplateSubscene = "Assets/Scenes/BrightwaterHollow/Entities.unity";
    const string DungeonPath = "Assets/Data/Dungeons/TidewrackDunes.asset";
    const string LootFrom = "Assets/Data/Dungeons/BrightwaterHollow.asset";
    const string EnemyFolder = "Assets/Data/Enemies/";
    const string PortalPrefab = "Assets/Prefabs/Portal.prefab";
    const string HubSubscene = "Assets/Scenes/Hub/Entities.unity";
    const string PlacementsPath = "Assets/Data/Level/Biomes/TidewrackDunes/TidewrackDunesPlacements.asset";

    public const int Width = 26, Height = 26;
    static readonly Vector2Int Start = new Vector2Int(13, 3);

    // The beach kit's corner connections (pl_wfc_kit CONNECTIONS)
    const int Floor = 0, Ocean = 10;
    const int OceanDepth = 2;      // Corner rows of ocean along the edge: one full cell of sea, then the shore

    [MenuItem("Tools/Level/Build Tidewrack Dunes")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var dungeon = BuildDungeon();
        BuildPlacements();
        AssetDatabase.SaveAssets();
        CopyScenes();
        var biome = BiomeTileSets.All.First(b => b.Name == "TidewrackDunes");
        BiomeTileSets.ApplyToScene(biome, ScenePath, SubscenePath);
        PaintLevel(dungeon);
        AddPortalToHub();
        AddToBuild();
        AssetDatabase.SaveAssets();
        Debug.Log($"Tidewrack Dunes built: {Width}x{Height} cells, scene {ScenePath}.");
    }

    // ---------- dungeon ----------

    static DungeonDefinition BuildDungeon()
    {
        var dungeon = AssetDatabase.LoadAssetAtPath<DungeonDefinition>(DungeonPath);
        if (dungeon == null)
        {
            dungeon = ScriptableObject.CreateInstance<DungeonDefinition>();
            dungeon.Id = System.Guid.NewGuid().ToString("N");
            AssetDatabase.CreateAsset(dungeon, DungeonPath);
        }
        var loot = AssetDatabase.LoadAssetAtPath<DungeonDefinition>(LootFrom);
        dungeon.Name = "Tidewrack Dunes";
        dungeon.KillLootTable = loot.KillLootTable;
        dungeon.CompletionLootTable = loot.CompletionLootTable;
        dungeon.ReturnPortal = loot.ReturnPortal;
        dungeon.CompletionExperience = 300;
        dungeon.TimeLimit = 300f;
        dungeon.Steps = new List<DungeonStep> { new DungeonStep { Kind = DungeonStepKind.KillEnemies, KillPercent = 65f } };
        EditorUtility.SetDirty(dungeon);
        return dungeon;
    }

    // Groups spawn this far from the nearest player: beyond the camera's view, so they're standing there as it comes into sight
    public const float TriggerRadius = 30f;

    // Denser than Brightwater Hollow: spawners 11 m apart instead of 22 (about 28 groups a level), groups of 3-5; Slimes only
    // as a few among others
    public static LevelPlacementSet BuildPlacements()
    {
        var set = AssetDatabase.LoadAssetAtPath<LevelPlacementSet>(PlacementsPath);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<LevelPlacementSet>();
            // +15% enemies per difficulty, at most 3x (the set's defaults); tuned on the asset from then on
            AssetDatabase.CreateAsset(set, PlacementsPath);
        }
        set.Rules = new List<PlacementRule>
        {
            new PlacementRule
            {
                Name = "Beach encounters", Kind = PlacementKind.EnemySpawner, Spacing = 11f, ClearRadius = 1.5f,
                MinDistanceFromStart = 25f, MaxSlope = 25f, TriggerRadius = TriggerRadius, SpawnRadius = 3.5f,
                Groups = new List<PlacementEnemyGroup>
                {
                    Group(1f, ("Spitcap", 3), ("Slime", 1)),
                    Group(1f, ("TankTurtle", 2), ("Spitcap", 2)),
                    Group(1f, ("TankTurtle", 1), ("SandWorm", 2), ("Spitcap", 1)),
                    Group(1f, ("SandWorm", 3)),
                    Group(1f, ("SandWorm", 2), ("TankTurtle", 1)),
                    Group(0.5f, ("Slime", 3), ("Spitcap", 1)),
                },
            },
        };
        EditorUtility.SetDirty(set);
        return set;
    }

    static PlacementEnemyGroup Group(float weight, params (string Enemy, int Count)[] enemies) =>
        new PlacementEnemyGroup
        {
            Weight = weight,
            Enemies = enemies.Select(g => new EnemySpawner.Entry
            {
                Definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"{EnemyFolder}{g.Enemy}.asset"), Count = g.Count,
            }).ToList(),
        };

    // ---------- the level ----------

    // The scene starts as a copy of Brightwater Hollow's (camera, light, volume, Core subscene); its level subscene is its own
    static void CopyScenes()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;
        AssetDatabase.CreateFolder("Assets/Scenes", "TidewrackDunes");
        AssetDatabase.CopyAsset(TemplateSubscene, SubscenePath);
        AssetDatabase.CopyAsset(TemplateScene, ScenePath);
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var template = AssetDatabase.LoadAssetAtPath<SceneAsset>(TemplateSubscene);
        foreach (var subscene in Object.FindObjectsByType<Unity.Scenes.SubScene>())
            if (subscene.SceneAsset == template)
            {
                subscene.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(SubscenePath);
                EditorUtility.SetDirty(subscene);
            }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void PaintLevel(DungeonDefinition dungeon)
    {
        var scene = EditorSceneManager.OpenScene(SubscenePath, OpenSceneMode.Single);
        var layout = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<LevelLayoutAuthoring>(true)).First(l => l != null);
        layout.Kind = AreaKind.Dungeon;
        layout.Dungeon = dungeon;
        layout.Width = Width;
        layout.Height = Height;
        layout.PlayerStart = Start;
        layout.Border = WfcCornerRule.NotWalkable;
        layout.Mode = LevelGenerationMode.GenerateAtRuntime;
        layout.RandomSeedEachPlay = true;
        layout.HillHeight = 0.4f;      // Gentle: the dunes are the high ground
        layout.FlatEdge = OceanDepth;  // The ocean lies flat, so the sea plane (BiomeKitBuilder.SaveSea) meets its outer cells
        layout.BendAngle = 0f;         // Straight: the sea plane's hole for the level is square (BiomeKitBuilder.SaveSea)
        layout.Placements = AssetDatabase.LoadAssetAtPath<LevelPlacementSet>(PlacementsPath);
        layout.ForcedTiles.Clear();
        layout.Pieces.Clear();
        layout.Landmarks.Clear();
        layout.EnemySpawners.Clear();
        layout.Prefabs.Clear();
        layout.ClearCornerRules();

        // The ocean all around: the border players can't cross (Not Walkable, not Water)
        for (int y = 0; y <= Height; y++)
            for (int x = 0; x <= Width; x++)
                if (x < OceanDepth || y < OceanDepth || x > Width - OceanDepth || y > Height - OceanDepth)
                    layout.SetCornerRule(x, y, WfcCornerRule.NotWalkable, Ocean);

        // The start: open sand by the south shore (a row of corners in from the ocean: the shallows need it)
        for (int y = OceanDepth + 1; y <= Start.y + 3; y++)
            for (int x = Start.x - 3; x <= Start.x + 3; x++)
                layout.SetCornerRule(x, y, WfcCornerRule.Walkable, Floor);

        EditorUtility.SetDirty(layout);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ---------- the way there ----------

    // An always-open portal in the Hub, between Brightwater Hollow's and Test Swarm's. Its Dungeon gives the portal card
    // its difficulty picker; set on an existing portal too
    static void AddPortalToHub()
    {
        var scene = EditorSceneManager.OpenScene(HubSubscene, OpenSceneMode.Single);
        var portal = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "Portal to TidewrackDunes");
        if (portal == null)
        {
            portal = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PortalPrefab), scene);
            portal.name = "Portal to TidewrackDunes";
            portal.transform.position = new Vector3(34f, 0f, 22f);
        }
        var authoring = portal.GetComponent<PortalAuthoring>();
        authoring.Scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        authoring.DisplayName = "Tidewrack Dunes";
        authoring.Dungeon = AssetDatabase.LoadAssetAtPath<DungeonDefinition>(DungeonPath);
        PrefabUtility.RecordPrefabInstancePropertyModifications(authoring);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void AddToBuild()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == ScenePath)) return;
        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
