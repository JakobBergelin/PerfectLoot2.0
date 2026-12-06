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
    public float DiveTime;      // Seconds of the dive at the start of the telegraph: a hop, then sinking out of sight
    public float Depth;         // Meters under the floor while it tunnels
    public float HopHeight;     // Meters it hops up in the dive's first half, turning toward the spot

    public bool Underground;    // Diving or tunnelling: it moves itself, not UnitMoverSystem, takes no damage and units pass through it
    public bool Hidden;         // Sunk out of sight: its model and health bar hide (NetUnitFeedback.Burrowed)
    public float3 Start;        // Where it dove
    public float Lift;          // Its height over the floor where it dove, to come up at the same height elsewhere
    public quaternion Facing;   // Its turn when it dove: it turns from this to Heading in the air
    public quaternion Heading;  // Level, toward the spot it tunnels to: it tips forward from this as it dives, head first
}

/// <summary>
/// Burrow: while its cast runs the unit hops up, turning toward the cast's spot in the air, and comes down head first to sink
/// Depth under the floor, all in DiveTime (seen sinking; hidden once under), then tunnels in a straight line to the
/// cast's spot, Invulnerable and Phased the whole way. As the marker fills it comes up there: a hit on everything within
/// Radius. A cancelled cast (frozen, say) brings it up where it is. Its cooldown, counted from the dive, is how long it
/// lingers above ground before diving again.
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup))]
[UpdateAfter(typeof(EnemySkillCastSystem))]
[BurstCompile]
public partial struct EnemyBurrowSystem : ISystem
{
    const float DivePitch = 75f;    // Degrees it tips forward by the time it is under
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
                transform.ValueRW.Rotation = Level(transform.ValueRO.Rotation);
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
                    burrow.Facing = Level(transform.ValueRO.Rotation);
                    burrow.Heading = quaternion.LookRotationSafe(math.normalizesafe(new float3(c.Direction.x, 0f, c.Direction.z), math.forward(transform.ValueRO.Rotation)), math.up());
                    invulnerables[entity] = new Invulnerable { TimeRemaining = c.TimeRemaining + 1f, Duration = c.TimeRemaining + 1f };
                    invulnerables.SetComponentEnabled(entity, true);
                    phaseds.SetComponentEnabled(entity, true);
                }
                // Hops (first half of the dive), sinks (second half), then tunnels the rest of the telegraph
                float elapsed = c.Duration - c.TimeRemaining;
                float dive = burrow.DiveTime > 0f ? math.saturate(elapsed / burrow.DiveTime) : 1f;
                float hop = math.saturate(dive * 2f), sink = math.saturate(dive * 2f - 1f);
                float travel = math.saturate((elapsed - burrow.DiveTime) / math.max(c.Duration - burrow.DiveTime, 0.01f));
                var end = new float3(c.Position.x, burrow.Start.y, c.Position.z);
                float height = burrow.HopHeight * 4f * hop * (1f - hop) - burrow.Depth * sink;
                transform.ValueRW.Position = math.lerp(burrow.Start, end, travel) + new float3(0f, height, 0f);
                burrow.Hidden = sink >= 1f;     // Seen sinking into the sand, then gone
                // Turns toward the spot in the air and tips forward all the way down, so it goes in head first (a positive
                // turn about its right axis points its nose down)
                var turn = math.slerp(burrow.Facing, burrow.Heading, math.smoothstep(0f, 1f, hop));
                transform.ValueRW.Rotation = math.mul(turn, quaternion.RotateX(math.radians(DivePitch) * dive));
            }
            else if (burrow.Underground)
            {
                // Cancelled: back up where it is
                transform.ValueRW.Position = Surface(physics, burrow, transform.ValueRO.Position);
                transform.ValueRW.Rotation = Level(transform.ValueRO.Rotation);
                Surfaced(ref burrow, entity, ref invulnerables, ref phaseds);
            }
        }
    }

    static float3 Surface(in PhysicsWorldSingleton physics, in EnemyBurrow burrow, float3 at)
    {
        var ground = TelegraphUtil.OnGround(physics, new float3(at.x, burrow.Start.y, at.z));
        return new float3(at.x, ground.y + burrow.Lift, at.z);
    }

    // Upright again, facing the same way
    static quaternion Level(quaternion rotation)
    {
        var forward = math.forward(rotation);
        return quaternion.LookRotationSafe(math.normalizesafe(new float3(forward.x, 0f, forward.z), math.forward()), math.up());
    }

    static void Surfaced(ref EnemyBurrow burrow, Entity entity, ref ComponentLookup<Invulnerable> invulnerables, ref ComponentLookup<Phased> phaseds)
    {
        if (!burrow.Underground) return;
        burrow.Underground = false;
        burrow.Hidden = false;
        invulnerables.SetComponentEnabled(entity, false);
        phaseds.SetComponentEnabled(entity, false);
    }
}
