using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;

/// <summary>A spot a player stood on safely (RespawnCheckpointSystem). Key: RespawnCheckpoints.Key of the player.</summary>
public struct RespawnCheckpoint : IBufferElementData
{
    public int Key;
    public float3 Position;
}

/// <summary>Where a player was last seen alive, so a respawn knows where they died.</summary>
public struct RespawnLastSeen : IBufferElementData
{
    public int Key;
    public float3 Position;
}

/// <summary>Singleton holding every player's checkpoints and last seen position (both buffers). A new level's world starts empty.</summary>
public struct RespawnCheckpointStore : IComponentData { }

/// <summary>
/// On the host: leaves a trail of checkpoints behind every player, with nothing placed by hand. A player's spot becomes a
/// checkpoint when it is Spacing from their newest one, on the ground, and no living enemy is within SafeRadius. A
/// player keeps their newest MaxPerPlayer. RespawnCheckpoints.TryFind picks where a dead player comes back.
/// </summary>
[WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
[UpdateInGroup(typeof(SimulationSystemGroup))]
public partial struct RespawnCheckpointSystem : ISystem
{
    const float Interval = 0.5f;
    const float Spacing = 8f;
    const int MaxPerPlayer = 32;
    // The player's feet may be this far above the ground found under them (not mid-jump or over a gap)
    const float MaxGroundGap = 1.5f;

    float _nextCheck;

    public void OnCreate(ref SystemState state)
    {
        var store = state.EntityManager.CreateEntity(typeof(RespawnCheckpointStore));
        state.EntityManager.AddBuffer<RespawnCheckpoint>(store);
        state.EntityManager.AddBuffer<RespawnLastSeen>(store);
    }

    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        var store = SystemAPI.GetSingletonEntity<RespawnCheckpointStore>();

        // Last seen: every frame, so a death is placed where it happened
        var lastSeen = entityManager.GetBuffer<RespawnLastSeen>(store);
        foreach (var (owner, player, health, transform) in
                 SystemAPI.Query<RefRO<GhostOwner>, RefRO<NetPlayer>, RefRO<Health>, RefRO<LocalTransform>>().WithAll<Player>())
            if (health.ValueRO.CurrentValue > 0f)
                Set(lastSeen, RespawnCheckpoints.Key(owner.ValueRO.NetworkId, player.ValueRO.LocalIndex), transform.ValueRO.Position);

        float now = (float)SystemAPI.Time.ElapsedTime;
        if (now < _nextCheck) return;
        _nextCheck = now + Interval;
        if (!LevelGeneration.GroundPlacement.TryGetCollisionWorld(entityManager, out var collisionWorld)) return;

        using var enemies = RespawnCheckpoints.LivingEnemies(entityManager);
        var checkpoints = entityManager.GetBuffer<RespawnCheckpoint>(store);
        foreach (var (owner, player, health, transform) in
                 SystemAPI.Query<RefRO<GhostOwner>, RefRO<NetPlayer>, RefRO<Health>, RefRO<LocalTransform>>().WithAll<Player>())
        {
            if (health.ValueRO.CurrentValue <= 0f) continue;
            int key = RespawnCheckpoints.Key(owner.ValueRO.NetworkId, player.ValueRO.LocalIndex);
            float3 position = transform.ValueRO.Position;
            if (Newest(checkpoints, key, out var newest) && math.distance(newest, position) < Spacing) continue;
            if (!LevelGeneration.GroundPlacement.TryFindGround(collisionWorld, position, out var ground) || position.y - ground.y > MaxGroundGap) continue;
            if (!RespawnCheckpoints.IsSafe(enemies, position)) continue;
            Add(checkpoints, key, position);
        }
    }

    static void Set(DynamicBuffer<RespawnLastSeen> buffer, int key, float3 position)
    {
        for (int i = 0; i < buffer.Length; i++)
            if (buffer[i].Key == key)
            {
                buffer[i] = new RespawnLastSeen { Key = key, Position = position };
                return;
            }
        buffer.Add(new RespawnLastSeen { Key = key, Position = position });
    }

    static bool Newest(DynamicBuffer<RespawnCheckpoint> buffer, int key, out float3 position)
    {
        position = default;
        for (int i = buffer.Length - 1; i >= 0; i--)
            if (buffer[i].Key == key)
            {
                position = buffer[i].Position;
                return true;
            }
        return false;
    }

    // Newest last; past MaxPerPlayer the player's oldest goes
    static void Add(DynamicBuffer<RespawnCheckpoint> buffer, int key, float3 position)
    {
        int count = 0, oldest = -1;
        for (int i = 0; i < buffer.Length; i++)
            if (buffer[i].Key == key)
            {
                if (oldest < 0) oldest = i;
                count++;
            }
        if (count >= MaxPerPlayer) buffer.RemoveAt(oldest);
        buffer.Add(new RespawnCheckpoint { Key = key, Position = position });
    }
}

/// <summary>Where a dead player respawns, on the host (CharacterManager, NetPlayerSpawnSystem).</summary>
public static class RespawnCheckpoints
{
    /// <summary>No living enemy within this of a checkpoint, when it's left and when it's picked.</summary>
    public const float SafeRadius = 12f;
    /// <summary>A living player of another machine within this of where the player died is respawned next to.</summary>
    public const float PartnerDistance = 30f;

    public static int Key(int networkId, int localIndex) => networkId * GameInput.MaxPlayers + localIndex;

    /// <summary>
    /// Next to another machine's living player within PartnerDistance of where this player died; else this player's newest
    /// checkpoint with no living enemy within SafeRadius now. False when there's neither (respawn at the level's start).
    /// </summary>
    public static bool TryFind(EntityManager entityManager, int networkId, int localIndex, out float3 position)
    {
        position = default;
        using var storeQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<RespawnCheckpointStore>());
        if (storeQuery.IsEmpty) return false;
        var store = storeQuery.GetSingletonEntity();
        int key = Key(networkId, localIndex);

        if (TryLastSeen(entityManager.GetBuffer<RespawnLastSeen>(store, true), key, out var died) &&
            TryNearbyPartner(entityManager, networkId, died, out position)) return true;

        using var enemies = LivingEnemies(entityManager);
        var checkpoints = entityManager.GetBuffer<RespawnCheckpoint>(store, true);
        for (int i = checkpoints.Length - 1; i >= 0; i--)
            if (checkpoints[i].Key == key && IsSafe(enemies, checkpoints[i].Position))
            {
                position = checkpoints[i].Position;
                return true;
            }
        return false;
    }

    public static NativeList<float3> LivingEnemies(EntityManager entityManager)
    {
        var positions = new NativeList<float3>(Allocator.Temp);
        using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Enemy>(), ComponentType.ReadOnly<Health>(), ComponentType.ReadOnly<LocalTransform>());
        using var healths = query.ToComponentDataArray<Health>(Allocator.Temp);
        using var transforms = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        for (int i = 0; i < healths.Length; i++)
            if (healths[i].CurrentValue > 0f) positions.Add(transforms[i].Position);
        return positions;
    }

    public static bool IsSafe(NativeList<float3> enemies, float3 position)
    {
        foreach (var enemy in enemies)
            if (math.distancesq(enemy, position) < SafeRadius * SafeRadius) return false;
        return true;
    }

    static bool TryLastSeen(DynamicBuffer<RespawnLastSeen> buffer, int key, out float3 position)
    {
        position = default;
        foreach (var seen in buffer)
            if (seen.Key == key)
            {
                position = seen.Position;
                return true;
            }
        return false;
    }

    // The nearest living player of another machine (a couch partner is found before this, by NetPlayerSetup.TryFindPartner)
    static bool TryNearbyPartner(EntityManager entityManager, int networkId, float3 died, out float3 position)
    {
        position = default;
        float best = PartnerDistance * PartnerDistance;
        bool found = false;
        using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Player>(), ComponentType.ReadOnly<GhostOwner>(),
            ComponentType.ReadOnly<Health>(), ComponentType.ReadOnly<LocalTransform>());
        using var owners = query.ToComponentDataArray<GhostOwner>(Allocator.Temp);
        using var healths = query.ToComponentDataArray<Health>(Allocator.Temp);
        using var transforms = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        for (int i = 0; i < owners.Length; i++)
        {
            if (owners[i].NetworkId == 0 || owners[i].NetworkId == networkId || healths[i].CurrentValue <= 0f) continue;
            float distance = math.distancesq(transforms[i].Position, died);
            if (distance > best) continue;
            best = distance;
            position = transforms[i].Position;
            found = true;
        }
        return found;
    }
}
