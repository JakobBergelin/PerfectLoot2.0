using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

/// <summary>Burrow: dives as its cast begins, tunnels to the spot its target stood on and bursts out there, hitting everything within Radius.</summary>
public struct EnemyBurrow : IComponentData
{
    public float Damage;
    public DamageType Type;
    public float Radius;        // Its Circle telegraph's size, so the hit matches the marker
    public float HitForce;
    public float DiveTime;      // Seconds to sink out of sight, at the start of the telegraph
    public float Depth;         // Meters under the floor while it tunnels

    public bool Underground;    // Diving or tunnelling: it moves itself, not UnitMoverSystem, takes no damage and units pass through it
    public float3 Start;        // Where it dove
    public float Lift;          // Its height over the floor where it dove, to come up at the same height elsewhere
}

/// <summary>
/// Burrow: while its cast runs the unit sinks Depth under the floor in DiveTime, then tunnels in a straight line to the
/// cast's spot, Invulnerable and Phased the whole way. As the marker fills it comes up there: a hit on everything within
/// Radius. A cancelled cast (frozen, say) brings it up where it is. Its cooldown, counted from the dive, is how long it
/// lingers above ground before diving again.
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup))]
[UpdateAfter(typeof(EnemySkillCastSystem))]
[BurstCompile]
public partial struct EnemyBurrowSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
        state.RequireForUpdate<PhysicsWorldSingleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var commandBuffer = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);
        var physics = SystemAPI.GetSingleton<PhysicsWorldSingleton>();
        var companions = SystemAPI.GetComponentLookup<Companion>(true);
        var invulnerables = SystemAPI.GetComponentLookup<Invulnerable>();
        var phaseds = SystemAPI.GetComponentLookup<Phased>();

        foreach (var (burrowRef, cast, slots, fires, transform, entity) in
                 SystemAPI.Query<RefRW<EnemyBurrow>, RefRO<EnemySkillCast>, DynamicBuffer<EnemySkillSlot>, DynamicBuffer<EnemySkillFire>, RefRW<LocalTransform>>().WithEntityAccess())
        {
            ref var burrow = ref burrowRef.ValueRW;
            bool emerged = false;
            foreach (var fire in fires)
            {
                if (fire.Type != EnemySkillType.Burrow) continue;
                emerged = true;
                transform.ValueRW.Position = Surface(physics, burrow, fire.Position);
                Surfaced(ref burrow, entity, ref invulnerables, ref phaseds);

                bool isCompanion = companions.HasComponent(entity);
                EnemySkillSide.Of(entity, isCompanion, isCompanion ? companions[entity].Owner : Entity.Null, out var source, out var targetType);
                var hitTransform = new LocalTransform { Position = fire.Position, Rotation = quaternion.identity, Scale = 1f };
                EnemySkillSide.SpawnHit(commandBuffer, entity, source, targetType, isCompanion, hitTransform,
                    new Attack { Origin = new DamageOrigin { Unit = entity }, Damage = burrow.Damage, Type = burrow.Type, Radius = burrow.Radius, DamageHierarchy = DamageHierarchy.Main, HitForce = burrow.HitForce });
            }
            if (emerged) continue;

            var c = cast.ValueRO;
            bool burrowing = c.Active && c.Slot < slots.Length && slots[c.Slot].Type == EnemySkillType.Burrow;
            if (burrowing)
            {
                if (!burrow.Underground)
                {
                    burrow.Underground = true;
                    burrow.Start = transform.ValueRO.Position;
                    burrow.Lift = burrow.Start.y - TelegraphUtil.OnGround(physics, burrow.Start).y;
                    invulnerables[entity] = new Invulnerable { TimeRemaining = c.TimeRemaining + 1f, Duration = c.TimeRemaining + 1f };
                    invulnerables.SetComponentEnabled(entity, true);
                    phaseds.SetComponentEnabled(entity, true);
                }
                // Sinks first, then tunnels the rest of the telegraph
                float elapsed = c.Duration - c.TimeRemaining;
                float sink = burrow.DiveTime > 0f ? math.saturate(elapsed / burrow.DiveTime) : 1f;
                float travel = math.saturate((elapsed - burrow.DiveTime) / math.max(c.Duration - burrow.DiveTime, 0.01f));
                var end = new float3(c.Position.x, burrow.Start.y, c.Position.z);
                transform.ValueRW.Position = math.lerp(burrow.Start, end, travel) - new float3(0f, burrow.Depth * sink, 0f);
            }
            else if (burrow.Underground)
            {
                // Cancelled: back up where it is
                transform.ValueRW.Position = Surface(physics, burrow, transform.ValueRO.Position);
                Surfaced(ref burrow, entity, ref invulnerables, ref phaseds);
            }
        }
    }

    static float3 Surface(in PhysicsWorldSingleton physics, in EnemyBurrow burrow, float3 at)
    {
        var ground = TelegraphUtil.OnGround(physics, new float3(at.x, burrow.Start.y, at.z));
        return new float3(at.x, ground.y + burrow.Lift, at.z);
    }

    static void Surfaced(ref EnemyBurrow burrow, Entity entity, ref ComponentLookup<Invulnerable> invulnerables, ref ComponentLookup<Phased> phaseds)
    {
        if (!burrow.Underground) return;
        burrow.Underground = false;
        invulnerables.SetComponentEnabled(entity, false);
        phaseds.SetComponentEnabled(entity, false);
    }
}
