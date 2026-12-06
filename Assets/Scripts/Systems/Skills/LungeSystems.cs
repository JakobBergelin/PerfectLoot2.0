using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

/// <summary>
/// Lunge: a fast thrust toward the cursor, Range meters at Speed, stopped by walls like Dash (DashSystem.DashEnd). The
/// first living enemy it touches stops it: that enemy is hit for weapon damage × WeaponDamageMultiplier (physical) and is
/// Exposed for ExposedDuration (every hit against it gets CriticalChanceBonus more critical chance, from anyone; it
/// lands before the Lunge's own hit). The use counts when it stops (a Mobility and Melee use, the Thrust clip). While
/// lunging it moves the unit itself (UnitMoverSystem and CharacterMovementSystem skip it).
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SkillSystemGroup))]
public partial struct LungeSystem : ISystem
{
    const float ContactRadius = 0.9f;   // Meters around the unit an enemy stops it at
    const float HitRadius = 0.3f;       // The hit, on the enemy's centre: little more than that enemy

    Random _random;

    // Not Burst: Environment.TickCount doesn't exist in Burst code in builds (crashes on start)
    public void OnCreate(ref SystemState state)
    {
        _random = Random.CreateFromIndex((uint)System.Environment.TickCount);
        state.RequireForUpdate<PhysicsWorldSingleton>();
        state.RequireForUpdate<MovementConfig>();
        state.RequireForUpdate<Lunge>();
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
        var config = SystemAPI.GetSingleton<MovementConfig>();
        var commandBuffer = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);
        float minWalkableNormalY = math.cos(math.radians(config.MaxSlope));
        float deltaTime = SystemAPI.Time.DeltaTime;
        var exposedLookup = SystemAPI.GetComponentLookup<Exposed>();
        state.CompleteDependency();  // The lookup is used here on the main thread; TimedEffectSystem ticks it in a job
        var enemyFilter = new CollisionFilter { BelongsTo = ~0u, CollidesWith = (uint)CollisionLayerHelper.AnyEnemy, GroupIndex = 0 };
        var hits = new NativeList<DistanceHit>(Allocator.Temp);

        // Lunging, and the cooldown
        foreach (var (lunge, localTransform, collider, stats, skillBuffer, entity) in
                 SystemAPI.Query<RefRW<Lunge>, RefRW<LocalTransform>, RefRO<PhysicsCollider>, RefRO<CalculatedStats>, DynamicBuffer<Skill>>()
                          .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
        {
            ref var l = ref lunge.ValueRW;
            l.Elapsed = math.min(l.Elapsed + deltaTime, SkillUtil.Cooldown(l.Cooldown, stats.ValueRO.Value));
            if (!l.Lunging) continue;

            // The first living enemy in reach stops it
            var position = localTransform.ValueRO.Position;
            if (TryFindEnemy(ref state, world, hits, enemyFilter, position, out var enemy, out var enemyPosition))
            {
                l.Lunging = false;
                var statBlock = stats.ValueRO.Value;
                float duration = l.ExposedDuration;
                if (duration > 0f && exposedLookup.HasComponent(enemy))
                    EffectApply.Refresh(exposedLookup, enemy, duration).ValueRW.CriticalChanceBonus = l.CriticalChanceBonus;

                float weaponDamage = statBlock.WeaponDamage + _random.NextFloat(-statBlock.WeaponDamageRange, statBlock.WeaponDamageRange);
                var hit = commandBuffer.CreateEntity();
                commandBuffer.AddComponent(hit, new LocalTransform { Position = enemyPosition, Rotation = localTransform.ValueRO.Rotation, Scale = 1f });
                commandBuffer.AddComponent(hit, new Attack { Origin = DamageLabel.Lunge, Damage = weaponDamage * l.WeaponDamageMultiplier, Type = DamageType.Physical, Radius = HitRadius, DamageHierarchy = DamageHierarchy.Main });
                commandBuffer.AddComponent(hit, new Source { Entity = entity });
                commandBuffer.AddComponent(hit, new AttackTarget { TargetType = TargetType.Enemy });
                commandBuffer.AddComponent(hit, new InitializeFromSource());
                commandBuffer.AddComponent(hit, new DestroyWithChildren());   // A single-frame hit
                SkillUtil.MarkUsed(skillBuffer, SkillType.Lunge);
                continue;
            }

            var offset = l.End.xz - position.xz;
            float remaining = math.length(offset);
            float step = l.Speed * deltaTime;
            if (remaining > step)
            {
                // On the floor where there is some; over water or a gap it keeps its height
                position.xz += offset / remaining * step;
                float bottom = UnitMovement.BottomOffset(collider.ValueRO, localTransform.ValueRO.Rotation, localTransform.ValueRO.Scale);
                if (UnitMovement.TryFindFloor(world, position, bottom, config.StepHeight, config.StepHeight + 0.5f, FloorLayers(ref state, entity), out float floorY))
                    position.y = floorY + bottom + UnitMovement.Skin;
                localTransform.ValueRW.Position = position;
                continue;
            }

            // Nothing in the way: it just moved the unit
            localTransform.ValueRW.Position = l.End;
            l.Lunging = false;
            SkillUtil.MarkUsed(skillBuffer, SkillType.Lunge);
        }

        // Start: toward the cursor
        foreach (var (lunge, localTransform, desiredDirection, inputs, collider, stats, entity) in
                 SystemAPI.Query<RefRW<Lunge>, RefRW<LocalTransform>, RefRW<DesiredDirection>, RefRO<InputsData>, RefRO<PhysicsCollider>, RefRO<CalculatedStats>>()
                          .WithEntityAccess())
        {
            ref var l = ref lunge.ValueRW;
            if (l.Lunging || l.Elapsed < SkillUtil.Cooldown(l.Cooldown, stats.ValueRO.Value)) continue;
            var position = localTransform.ValueRO.Position;
            var toCursor = inputs.ValueRO.MousePosition.xz - position.xz;
            var direction = math.lengthsq(toCursor) > 1e-4f ? math.normalize(new float3(toCursor.x, 0f, toCursor.y)) : desiredDirection.ValueRO.Direction;

            l.Elapsed = 0f;
            l.Lunging = true;
            l.End = DashSystem.DashEnd(world, collider.ValueRO, localTransform.ValueRO, entity, direction, l.Range, minWalkableNormalY, config.StepHeight, FloorLayers(ref state, entity));
            var rotation = quaternion.LookRotationSafe(direction, math.up());
            localTransform.ValueRW.Rotation = rotation;
            desiredDirection.ValueRW.Direction = direction;
            desiredDirection.ValueRW.Quaternion = rotation;
        }

        // Report cooldown and the lunge (after SkillActivationSystem's defaults)
        foreach (var (lunge, skillBuffer, stats) in SystemAPI.Query<RefRW<Lunge>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            int index = -1;
            if (SkillUtil.FindSkill(skillBuffer, SkillType.Lunge, ref index))
            {
                ref var skill = ref skillBuffer.ElementAt(index);
                SkillUtil.ApplyCooldownReduction(ref skill, ref lunge.ValueRW.Elapsed);
                float cooldown = SkillUtil.Cooldown(lunge.ValueRO.Cooldown, stats.ValueRO.Value);
                skill.State.CooldownDuration = cooldown;
                skill.State.CooldownRemaining = math.max(0f, cooldown - lunge.ValueRO.Elapsed);
                skill.State.IsActive = lunge.ValueRO.Lunging;
            }
        }
    }

    // Water counts as floor for units that can walk on it
    uint FloorLayers(ref SystemState state, Entity entity)
    {
        bool waterWalking = SystemAPI.HasComponent<WaterWalking>(entity) && SystemAPI.IsComponentEnabled<WaterWalking>(entity);
        return UnitMovement.GroundLayer | (waterWalking ? (uint)CollisionLayerHelper.Water : 0u);
    }

    // The nearest living enemy within ContactRadius of the unit
    bool TryFindEnemy(ref SystemState state, in CollisionWorld world, NativeList<DistanceHit> hits, CollisionFilter filter, float3 position, out Entity enemy, out float3 enemyPosition)
    {
        enemy = Entity.Null;
        enemyPosition = float3.zero;
        hits.Clear();
        world.OverlapSphere(position, ContactRadius, ref hits, filter);
        float best = float.MaxValue;
        foreach (var hit in hits)
        {
            if (hit.Distance >= best || !SystemAPI.HasComponent<Health>(hit.Entity) || !SystemAPI.HasComponent<LocalTransform>(hit.Entity)) continue;
            if (SystemAPI.GetComponent<Health>(hit.Entity).CurrentValue <= 0f) continue;
            best = hit.Distance;
            enemy = hit.Entity;
            enemyPosition = SystemAPI.GetComponent<LocalTransform>(hit.Entity).Position;
        }
        return enemy != Entity.Null;
    }
}
