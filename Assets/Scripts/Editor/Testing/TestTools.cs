using System.Collections.Generic;
using Enemies;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// One-call helpers for play-mode tests, made to be run from `unity command script eval` (or the Immediate window), best
/// in TestArena's test range (TestRangeBuilder). Everything acts on this machine's world and its first local player, and
/// nothing here touches assets or saves: close-ups use CameraMonoBehavior.TestFieldOfView, god mode refills health.
/// Leaving play mode switches everything off again.
/// </summary>
[InitializeOnLoad]
public static class TestTools
{
    /// <summary>Places in the test range (world positions on the floor), for Teleport and Spawn.</summary>
    public static readonly Dictionary<string, Vector3> Spots = new Dictionary<string, Vector3>
    {
        ["Start"] = new Vector3(32.5f, 0f, 12.5f),
        ["Ramps"] = new Vector3(15f, 0f, 15.5f),
        ["Steps"] = new Vector3(12f, 0f, 28f),
        ["Platform"] = new Vector3(8f, 2f, 44f),
        ["Water"] = new Vector3(10f, 0f, 48.5f),
        ["Corridors"] = new Vector3(46.5f, 0f, 11.5f),
        ["Lava"] = new Vector3(58.5f, 0f, 11.5f),
        ["ScaleWall"] = new Vector3(44f, 0f, 26f),
        ["AngledWalls"] = new Vector3(51.5f, 0f, 34f),
        ["FireFloor"] = new Vector3(26f, 0f, 35f),
        ["Boss"] = new Vector3(52f, 0f, 52f),
    };

    static bool _godMode;

    static TestTools()
    {
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += change =>
        {
            if (change != PlayModeStateChange.ExitingPlayMode) return;
            _godMode = false;
            CameraMonoBehavior.TestFieldOfView = 0f;
            Time.timeScale = 1f;
            // The virtual gamepads (Stick, JoinCouchPlayer)
            foreach (var device in new List<InputDevice>(InputSystem.devices))
                if (device.name.StartsWith("TestTools")) InputSystem.RemoveDevice(device);
        };
    }

    static EntityManager Entities => World.DefaultGameObjectInjectionWorld.EntityManager;

    /// <summary>This machine's first player, or Entity.Null.</summary>
    public static Entity Player()
    {
        if (!Application.isPlaying || World.DefaultGameObjectInjectionWorld == null) return Entity.Null;
        using var query = Entities.CreateEntityQuery(ComponentType.ReadOnly<Player>(), ComponentType.ReadOnly<LocalTransform>(), ComponentType.Exclude<RemotePlayer>());
        using var players = query.ToEntityArray(Allocator.Temp);
        return players.Length > 0 ? players[0] : Entity.Null;
    }

    public static Vector3 PlayerPosition() => Player() == Entity.Null ? Vector3.zero : (Vector3)Entities.GetComponentData<LocalTransform>(Player()).Position;

    /// <summary>Keeps this machine's players at full health until switched off or play mode ends.</summary>
    public static string GodMode(bool on = true)
    {
        _godMode = on;
        return $"god mode {(on ? "on" : "off")}";
    }

    static void Update()
    {
        if (!_godMode || !Application.isPlaying || World.DefaultGameObjectInjectionWorld == null) return;
        using var query = Entities.CreateEntityQuery(ComponentType.ReadWrite<Health>(), ComponentType.ReadOnly<Player>(), ComponentType.Exclude<RemotePlayer>());
        using var players = query.ToEntityArray(Allocator.Temp);
        foreach (var player in players)
        {
            var health = Entities.GetComponentData<Health>(player);
            if (health.CurrentValue >= health.MaxValue) continue;
            health.CurrentValue = health.MaxValue;
            Entities.SetComponentData(player, health);
        }
    }

    /// <summary>Moves the player to a spot (Spots) or a position. The host's own player only.</summary>
    public static string Teleport(string spot) => Spots.TryGetValue(spot, out var position) ? Teleport(position) : $"no spot {spot}: {string.Join(", ", Spots.Keys)}";

    public static string Teleport(Vector3 position)
    {
        var player = Player();
        if (player == Entity.Null) return "no player";
        var transform = Entities.GetComponentData<LocalTransform>(player);
        // The player's root is its capsule's centre, about a meter above its feet
        transform.Position = (float3)position + new float3(0f, 1.05f, 0f);
        Entities.SetComponentData(player, transform);
        return $"player at {transform.Position}";
    }

    /// <summary>
    /// Spawns an enemy (by its asset name in Assets/Data/Enemies) distance meters ahead of the player (+z) and side meters
    /// to its right, or at a spot. Returns the first enemy.
    /// </summary>
    public static Entity Spawn(string enemy, float distance, float side = 0f, int count = 1, float radius = 0f) =>
        SpawnAt(enemy, PlayerPosition() + new Vector3(side, 0f, distance), count, radius);

    public static Entity SpawnAt(string enemy, Vector3 position, int count = 1, float radius = 0f)
    {
        var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"Assets/Data/Enemies/{enemy}.asset");
        if (definition == null || EnemyManager.Instance == null) return Entity.Null;
        if (count == 1 && radius <= 0f) return EnemyManager.Instance.Spawn(definition, position);
        EnemyManager.Instance.SpawnGroup(definition, position, count, radius);
        return Entity.Null;
    }

    /// <summary>
    /// Hits every enemy within radius of the player, as the player: damage overkill times its health left (above 1 kills,
    /// before resistances), pushed away from the player by force (negative pulls). Dummies count too. Returns how many.
    /// </summary>
    public static int Hit(DamageType type, float force = 0f, bool crit = false, float overkill = 1.05f, float radius = 40f)
    {
        var player = Player();
        if (player == Entity.Null) return 0;
        var origin = Entities.GetComponentData<LocalTransform>(player).Position;
        using var query = Entities.CreateEntityQuery(ComponentType.ReadOnly<Enemy>(), ComponentType.ReadOnly<Health>(), ComponentType.ReadOnly<LocalTransform>());
        using var enemies = query.ToEntityArray(Allocator.Temp);
        int count = 0;
        foreach (var enemy in enemies)
        {
            var position = Entities.GetComponentData<LocalTransform>(enemy).Position;
            if (math.distance(position.xz, origin.xz) > radius || !Entities.HasBuffer<DamageInstance>(enemy)) continue;
            float health = Entities.GetComponentData<Health>(enemy).CurrentValue;
            var direction = math.normalizesafe(new float3(position.x - origin.x, 0f, position.z - origin.z), new float3(0f, 0f, 1f));
            Entities.GetBuffer<DamageInstance>(enemy).Add(new DamageInstance
            {
                Damage = health * overkill, Type = type, Hierarchy = DamageHierarchy.Main, Source = player,
                IsCrit = crit, HitDirection = direction, HitForce = force, IsCenterTarget = true,
            });
            count++;
        }
        return count;
    }

    /// <summary>Zooms the game camera to this field of view (0: back to the camera settings').</summary>
    public static string CloseUp(float fieldOfView = 16f)
    {
        CameraMonoBehavior.TestFieldOfView = fieldOfView;
        return fieldOfView > 0f ? $"field of view {fieldOfView}" : "field of view from the settings";
    }

    public static string SlowMotion(float scale = 0.2f)
    {
        Time.timeScale = scale;
        return $"time scale {scale}";
    }

    /// <summary>Renders the game camera (no UI) to a PNG at path. Returns the path.</summary>
    public static string Screenshot(string path, int width = 1280, int height = 720)
    {
        var rig = Object.FindAnyObjectByType<CameraMonoBehavior>();
        return rig == null ? "no game camera" : Render(rig.GetComponent<Camera>(), path, width, height);
    }

    /// <summary>A straight-down picture of the whole arena (the 65 m grid) to a PNG at path.</summary>
    public static string TopDown(string path, float size = 34f, int pixels = 1024)
    {
        var go = new GameObject("TestTools TopDown");
        try
        {
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = size;
            camera.farClipPlane = 300f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            go.transform.SetPositionAndRotation(new Vector3(32.5f, 120f, 32.5f), Quaternion.Euler(90f, 0f, 0f));
            return Render(camera, path, pixels, pixels);
        }
        finally { Object.DestroyImmediate(go); }
    }

    static string Render(Camera camera, string path, int width, int height)
    {
        var target = new RenderTexture(width, height, 24);
        var previous = camera.targetTexture;
        camera.targetTexture = target;
        camera.Render();
        camera.targetTexture = previous;
        var active = RenderTexture.active;
        RenderTexture.active = target;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        texture.Apply();
        RenderTexture.active = active;
        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        target.Release();
        Object.DestroyImmediate(target);
        return path;
    }

    /// <summary>
    /// Adds a virtual gamepad and joins it as couch co-op player 2, playing the account's first character player 1
    /// doesn't play (the shared camera follows both). Needs an account with two characters.
    /// </summary>
    public static string JoinCouchPlayer()
    {
        var account = AccountManager.Instance;
        if (account == null || account.Characters == null) return "no account";
        var pad = InputSystem.AddDevice<Gamepad>("TestTools Player2 Gamepad");
        foreach (var character in account.Characters)
            if (CoopManager.Join(pad, character)) return $"player 2 joined as {character.Name}";
        InputSystem.RemoveDevice(pad);
        return "couldn't join: nobody more can join here, or no character is free";
    }

    // Player 1's virtual gamepad (Stick, Press): each call changes only its own control, the rest stays as it was
    static Gamepad Pad => InputSystem.GetDevice("TestTools Player1 Gamepad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("TestTools Player1 Gamepad");

    // The pad's whole current state with one control changed (buttons are bits, so they can't be sent on their own),
    // processed at once: with the editor in the background its own input updates don't pick queued events up
    static void Send<T>(UnityEngine.InputSystem.InputControl<T> control, T value) where T : struct
    {
        using (UnityEngine.InputSystem.LowLevel.StateEvent.From(control.device, out var eventPtr))
        {
            control.WriteValueIntoEvent(value, eventPtr);
            InputSystem.QueueEvent(eventPtr);
        }
        InputSystem.Update();
    }

    /// <summary>
    /// Holds player 1's movement stick (a virtual gamepad: keyboard and mouse don't reach a play mode in the background)
    /// toward x (right) and y (up the screen); Stick(0, 0) lets go. Players move relative to the camera.
    /// </summary>
    public static string Stick(float x, float y)
    {
        Send(Pad.leftStick, new Vector2(x, y));
        return $"stick {x}, {y}";
    }

    /// <summary>
    /// Holds (or lets go of) player 1's key for a skill slot, 1 to 4: the gamepad control its Skill action is bound to
    /// (players can rebind them, Controls window).
    /// </summary>
    public static string Press(int slot, bool held = true)
    {
        if (slot < 1 || slot > 4) return "slots are 1 to 4";
        var pad = Pad;
        UnityEngine.InputSystem.InputControl<float> control = null;
        foreach (var binding in GameInput.Skill(slot - 1).bindings)
        {
            if (binding.groups == null || !binding.groups.Contains(GameInput.Gamepad)) continue;
            control = InputControlPath.TryFindControl(pad, binding.effectivePath) as UnityEngine.InputSystem.InputControl<float>;
            if (control != null) break;
        }
        if (control == null) return $"skill {slot} has no gamepad button";
        Send(control, held ? 1f : 0f);
        return $"skill {slot} ({control.name}) {(held ? "held" : "let go")}";
    }

    /// <summary>Equips a skill (its asset name in Assets/Data/ActiveSkills, e.g. "Swipe") in player 1's slot, 1 to 4.</summary>
    public static string Equip(int slot, string skill)
    {
        var manager = ActiveSkillManager.Instance;
        if (manager == null) return "no skill manager";
        var asset = AssetDatabase.LoadAssetAtPath<ActiveSkills.ActiveSkill>($"Assets/Data/ActiveSkills/{skill}.asset");
        if (asset == null) return $"no skill {skill}";
        var target = slot switch { 1 => manager.Slot1, 2 => manager.Slot2, 3 => manager.Slot3, 4 => manager.Slot4, _ => null };
        if (target == null) return "slots are 1 to 4";
        target.EquipSkill(asset);
        manager.PushSkills();
        return $"{skill} in slot {slot}";
    }

    /// <summary>Gives this machine's first player an area of effect bonus on top of its own (0.5 = +50%; 0 takes it away).</summary>
    public static string Area(float bonus)
    {
        var player = Player();
        if (player == Entity.Null) return "no player";
        var stats = Entities.GetComponentData<BaseStats>(player);
        stats.Value.AreaOfEffect = bonus;
        Entities.SetComponentData(player, stats);
        return $"area of effect +{bonus * 100f:0}% (base)";
    }

    /// <summary>Turns all of the first player's skill damage into an element, like an elemental conversion legendary; null stops it.</summary>
    public static string Convert(DamageType? element)
    {
        var player = Player();
        if (player == Entity.Null) return "no player";
        if (element is DamageType type)
        {
            if (Entities.HasComponent<ElementalConversion>(player)) Entities.SetComponentData(player, new ElementalConversion { Type = type });
            else Entities.AddComponentData(player, new ElementalConversion { Type = type });
            return $"skills deal {type}";
        }
        if (Entities.HasComponent<ElementalConversion>(player)) Entities.RemoveComponent<ElementalConversion>(player);
        return "no conversion";
    }

    /// <summary>A one-line summary of the enemies near the player and the death pieces, for checking a test's state.</summary>
    public static string Status(float radius = 40f)
    {
        var origin = PlayerPosition();
        using var query = Entities.CreateEntityQuery(ComponentType.ReadOnly<Enemy>(), ComponentType.ReadOnly<Health>(), ComponentType.ReadOnly<LocalTransform>());
        using var enemies = query.ToEntityArray(Allocator.Temp);
        var parts = new List<string>();
        foreach (var enemy in enemies)
        {
            var position = (Vector3)Entities.GetComponentData<LocalTransform>(enemy).Position;
            if (Vector3.Distance(position, origin) > radius) continue;
            var health = Entities.GetComponentData<Health>(enemy);
            parts.Add($"{enemy.Index} {health.CurrentValue:0}/{health.MaxValue:0} at {position.x:0.0},{position.z:0.0}");
        }
        using var pieces = Entities.CreateEntityQuery(ComponentType.ReadOnly<DeathPiece>());
        return $"player {origin}; {parts.Count} enemies: {string.Join("; ", parts)}; {pieces.CalculateEntityCount()} pieces";
    }
}
