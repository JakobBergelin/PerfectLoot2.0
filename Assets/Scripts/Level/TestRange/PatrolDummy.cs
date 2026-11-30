using Enemies;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// Test levels: a spot where an enemy (a dummy) spawns once the level is ready and then walks back and forth between
/// the spot and Offset from it, for moving targets (homing, leading projectiles, hazards on its way).
/// </summary>
public class PatrolDummyAuthoring : MonoBehaviour
{
    public EnemyDefinition Definition;
    [Tooltip("Where it walks to, from this spot (meters, world axes)")]
    public Vector3 Offset = new Vector3(10f, 0f, 0f);
    [Tooltip("Meters per second")]
    public float Speed = 3f;

    public class Baker : Baker<PatrolDummyAuthoring>
    {
        public override void Bake(PatrolDummyAuthoring authoring)
        {
            DependsOn(authoring.Definition);
            if (authoring.Definition == null) return;
            var position = (float3)authoring.transform.position;
            AddComponent(GetEntity(TransformUsageFlags.None), new PatrolSpot
            {
                Definition = authoring.Definition,
                From = position,
                To = position + (float3)authoring.Offset,
                Speed = authoring.Speed,
            });
        }
    }
}

/// <summary>A PatrolDummyAuthoring spot: spawns its enemy once (PatrolSpawnSystem).</summary>
public struct PatrolSpot : IComponentData
{
    public UnityObjectRef<EnemyDefinition> Definition;
    public float3 From, To;
    public float Speed;
    public bool Spawned;
}

/// <summary>An enemy walking back and forth between From and To (PatrolSystem), instead of its own movement.</summary>
public struct Patrol : IComponentData
{
    public float3 From, To;
    public float Speed;
    public bool Back;       // Walking to From
}

/// <summary>The host: spawns each PatrolSpot's enemy once the level is built, and makes it patrol.</summary>
public partial class PatrolSpawnSystem : SystemBase
{
    protected override void OnCreate() => RequireForUpdate<PatrolSpot>();

    protected override void OnUpdate()
    {
        if (!NetSession.IsHost || EnemyManager.Instance == null || !EnemyManager.Instance.IsReady) return;
        if (!LevelGeneration.LevelState.IsReady(EntityManager)) return;
        var waiting = new System.Collections.Generic.List<PatrolSpot>();
        foreach (var spot in SystemAPI.Query<RefRW<PatrolSpot>>())
        {
            if (spot.ValueRO.Spawned) continue;
            spot.ValueRW.Spawned = true;
            waiting.Add(spot.ValueRO);
        }
        // Spawning changes the world's structure: after the query
        foreach (var spot in waiting)
        {
            var enemy = EnemyManager.Instance.Spawn(spot.Definition.Value, spot.From);
            if (enemy != Entity.Null) EntityManager.AddComponentData(enemy, new Patrol { From = spot.From, To = spot.To, Speed = spot.Speed });
        }
    }
}

/// <summary>Walks patrolling enemies toward their next end, turning around when they reach it. After their own movement.</summary>
[UpdateInGroup(typeof(MovementSystemGroup))]
[UpdateAfter(typeof(EnemyMovementSystem))]
[UpdateBefore(typeof(UnitMoverSystem))]
[BurstCompile]
public partial struct PatrolSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (patrol, motion, transform) in SystemAPI.Query<RefRW<Patrol>, RefRW<UnitMotion>, RefRO<LocalTransform>>())
        {
            var target = patrol.ValueRO.Back ? patrol.ValueRO.From : patrol.ValueRO.To;
            var toTarget = (target - transform.ValueRO.Position).xz;
            if (math.lengthsq(toTarget) < 0.09f)
            {
                patrol.ValueRW.Back = !patrol.ValueRO.Back;
                motion.ValueRW.Velocity = float3.zero;
                continue;
            }
            var direction = math.normalize(toTarget);
            motion.ValueRW.Velocity = new float3(direction.x, 0f, direction.y) * patrol.ValueRO.Speed;
        }
    }
}
