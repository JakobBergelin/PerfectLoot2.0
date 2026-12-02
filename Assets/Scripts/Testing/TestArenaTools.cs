using System.Collections.Generic;
using Enemies;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// Test helpers that run in the game: used by TestArena's panel (TestArenaHUD) and by the editor's TestTools. They act on
/// this machine's world and its local players, and touch no assets or saves. Reset when play mode starts.
/// </summary>
public static class TestArenaTools
{
    /// <summary>Places in TestArena's test range (world positions on the floor), for Teleport and Spawn.</summary>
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

    /// <summary>Keeps this machine's players at full health (KeepPlayersAlive, called every frame).</summary>
    public static bool GodMode;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => GodMode = false;

    static bool TryGetEntities(out EntityManager entities)
    {
        var world = World.DefaultGameObjectInjectionWorld;
        entities = world != null && world.IsCreated ? world.EntityManager : default;
        return Application.isPlaying && world != null && world.IsCreated;
    }

    /// <summary>This machine's first player, or Entity.Null.</summary>
    public static Entity Player()
    {
        if (!TryGetEntities(out var entities)) return Entity.Null;
        using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<Player>(), ComponentType.ReadOnly<LocalTransform>(), ComponentType.Exclude<RemotePlayer>());
        using var players = query.ToEntityArray(Allocator.Temp);
        return players.Length > 0 ? players[0] : Entity.Null;
    }

    public static Vector3 PlayerPosition()
    {
        var player = Player();
        return player == Entity.Null ? Vector3.zero : (Vector3)World.DefaultGameObjectInjectionWorld.EntityManager.GetComponentData<LocalTransform>(player).Position;
    }

    /// <summary>The point distance meters ahead of player 1, the way it faces, on its floor; Vector3.zero without a player.</summary>
    public static Vector3 AheadOfPlayer(float distance)
    {
        var player = Player();
        if (player == Entity.Null) return Vector3.zero;
        var transform = World.DefaultGameObjectInjectionWorld.EntityManager.GetComponentData<LocalTransform>(player);
        var forward = math.normalizesafe(math.forward(transform.Rotation) * new float3(1f, 0f, 1f), new float3(0f, 0f, 1f));
        return (Vector3)(transform.Position + forward * distance);
    }

    /// <summary>Refills this machine's players' health while GodMode is on. Call once a frame.</summary>
    public static void KeepPlayersAlive()
    {
        if (!GodMode || !TryGetEntities(out var entities)) return;
        using var query = entities.CreateEntityQuery(ComponentType.ReadWrite<Health>(), ComponentType.ReadOnly<Player>(), ComponentType.Exclude<RemotePlayer>());
        using var players = query.ToEntityArray(Allocator.Temp);
        foreach (var player in players)
        {
            var health = entities.GetComponentData<Health>(player);
            if (health.CurrentValue >= health.MaxValue) continue;
            health.CurrentValue = health.MaxValue;
            entities.SetComponentData(player, health);
        }
    }

    /// <summary>Fills this machine's players' resource.</summary>
    public static void RefillResource()
    {
        if (!TryGetEntities(out var entities)) return;
        using var query = entities.CreateEntityQuery(ComponentType.ReadWrite<Resource>(), ComponentType.ReadOnly<Player>(), ComponentType.Exclude<RemotePlayer>());
        using var players = query.ToEntityArray(Allocator.Temp);
        foreach (var player in players)
        {
            var resource = entities.GetComponentData<Resource>(player);
            resource.CurrentValue = resource.MaxValue;
            entities.SetComponentData(player, resource);
        }
    }

    /// <summary>Moves player 1 to a spot (Spots) or a position. The host's own player only.</summary>
    public static string Teleport(string spot) => Spots.TryGetValue(spot, out var position) ? Teleport(position) : $"no spot {spot}: {string.Join(", ", Spots.Keys)}";

    public static string Teleport(Vector3 position)
    {
        var player = Player();
        if (player == Entity.Null) return "no player";
        var entities = World.DefaultGameObjectInjectionWorld.EntityManager;
        var transform = entities.GetComponentData<LocalTransform>(player);
        // The player's root is its capsule's centre, about a meter above its feet
        transform.Position = (float3)position + new float3(0f, 1.05f, 0f);
        entities.SetComponentData(player, transform);
        return $"player at {transform.Position}";
    }

    /// <summary>
    /// Hits every enemy within radius of player 1, as the player (without one: from nobody, around Start): damage overkill times its health left (above 1 kills,
    /// before resistances), pushed away from the player by force (negative pulls). gameReadyOnly: leaves the rest (the
    /// range's dummies) alone. Returns how many.
    /// </summary>
    public static int Hit(DamageType type, float force = 0f, bool crit = false, float overkill = 1.05f, float radius = 40f, bool gameReadyOnly = false)
    {
        if (!TryGetEntities(out var entities)) return 0;
        // Without a player (dead, or not spawned yet) the hit comes from nobody, around the range's start
        var player = Player();
        float3 origin = player == Entity.Null ? (float3)Spots["Start"] : entities.GetComponentData<LocalTransform>(player).Position;
        int count = 0;
        foreach (var enemy in Enemies(entities, gameReadyOnly))
        {
            var position = entities.GetComponentData<LocalTransform>(enemy).Position;
            if (math.distance(position.xz, origin.xz) > radius || !entities.HasBuffer<DamageInstance>(enemy)) continue;
            float health = entities.GetComponentData<Health>(enemy).CurrentValue;
            var direction = math.normalizesafe(new float3(position.x - origin.x, 0f, position.z - origin.z), new float3(0f, 0f, 1f));
            entities.GetBuffer<DamageInstance>(enemy).Add(new DamageInstance
            {
                Damage = health * overkill, Type = type, Hierarchy = DamageHierarchy.Main, Source = player,
                IsCrit = crit, HitDirection = direction, HitForce = force, IsCenterTarget = true,
            });
            count++;
        }
        return count;
    }

    /// <summary>Removes the game-ready enemies at once: no death, effects or loot. The range's dummies stay. Returns how many.</summary>
    public static int ClearEnemies()
    {
        if (!TryGetEntities(out var entities)) return 0;
        var cleared = Enemies(entities, gameReadyOnly: true);
        foreach (var enemy in cleared)
            if (!entities.HasComponent<DestroyWithChildren>(enemy)) entities.AddComponent<DestroyWithChildren>(enemy);
        return cleared.Count;
    }

    // Living enemies; gameReadyOnly: only those made from a game-ready definition
    static List<Entity> Enemies(EntityManager entities, bool gameReadyOnly)
    {
        var list = new List<Entity>();
        using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<Enemy>(), ComponentType.ReadOnly<Health>(), ComponentType.ReadOnly<LocalTransform>());
        using var enemies = query.ToEntityArray(Allocator.Temp);
        foreach (var enemy in enemies)
        {
            if (gameReadyOnly)
            {
                var definition = entities.HasComponent<UnitInfo>(enemy) ? entities.GetComponentData<UnitInfo>(enemy).Source.Value as EnemyDefinition : null;
                if (definition == null || !definition.GameReady) continue;
            }
            list.Add(enemy);
        }
        return list;
    }
}
