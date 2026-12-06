using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

/// <summary>
/// Leap: the unit jumps to the cursor (no further than Range) in an arc AirTime long, and on landing hits every enemy in
/// Radius (a one-frame physical attack, thrown outward by HitForce). The damage is weapon damage × WeaponDamageMultiplier
/// × (1 + Strength × DamagePerStrength). Like Teleport, walls don't stop it: the landing spot (TeleportSystem.TryFindLanding)
/// is picked at takeoff, and with none it isn't used. In the air the unit doesn't walk (UnitMoverSystem skips it) but can be
/// hit. The cooldown starts at takeoff; the use (Mobility) counts on landing.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SkillSystemGroup))]
public partial struct LeapSystem : ISystem
{
    Random _random;

    // Not Burst: Environment.TickCount doesn't exist in Burst code in builds (crashes on start)
    public void OnCreate(ref SystemState state)
    {
        _random = Random.CreateFromIndex((uint)System.Environment.TickCount);
        state.RequireForUpdate<PhysicsWorldSingleton>();
        state.RequireForUpdate<MovementConfig>();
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

        // In the air: along the arc, then the landing hit. Also while the skill is unequipped mid-jump, so it always lands.
        foreach (var (leap, localTransform, stats, skillBuffer, entity) in SystemAPI.Query<RefRW<Leap>, RefRW<LocalTransform>, RefRO<CalculatedStats>, DynamicBuffer<Skill>>()
                     .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
        {
            leap.ValueRW.Elapsed = math.min(leap.ValueRO.Elapsed + deltaTime, SkillUtil.Cooldown(leap.ValueRO.Cooldown, stats.ValueRO.Value));
            if (!leap.ValueRO.Airborne) continue;

            var l = leap.ValueRO;
            leap.ValueRW.AirElapsed += deltaTime;
            float t = math.saturate(leap.ValueRO.AirElapsed / math.max(l.AirTime, 1e-3f));
            localTransform.ValueRW.Position = math.lerp(l.Start, l.Target, t) + new float3(0f, l.Height * 4f * t * (1f - t), 0f);
            if (t < 1f) continue;

            leap.ValueRW.Airborne = false;
            var statBlock = stats.ValueRO.Value;
            float weaponDamage = statBlock.WeaponDamage + _random.NextFloat(-statBlock.WeaponDamageRange, statBlock.WeaponDamageRange);
            float damage = weaponDamage * l.WeaponDamageMultiplier * (1f + statBlock.Strength * l.DamagePerStrength);

            var hit = commandBuffer.CreateEntity();
            commandBuffer.AddComponent(hit, new LocalTransform { Position = l.Target, Rotation = quaternion.identity, Scale = 1f });
            commandBuffer.AddComponent(hit, new Attack { Origin = DamageLabel.Leap, Damage = damage, Type = DamageType.Physical, Radius = l.Radius, DamageHierarchy = DamageHierarchy.Main, HitForce = l.HitForce });
            commandBuffer.AddComponent(hit, new Source { Entity = entity });
            commandBuffer.AddComponent(hit, new AttackTarget { TargetType = TargetType.Enemy });
            commandBuffer.AddComponent(hit, new InitializeFromSource());
            commandBuffer.AddComponent(hit, new DestroyWithChildren());   // A single-frame hit

            // A use on landing (tagged Mobility, so it also raises MobilitySkillUsed)
            SkillUtil.MarkUsed(skillBuffer, SkillType.Leap);
        }

        // Takeoff
        foreach (var (leap, localTransform, inputs, collider, stats, entity) in
                 SystemAPI.Query<RefRW<Leap>, RefRW<LocalTransform>, RefRO<InputsData>, RefRO<PhysicsCollider>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            if (leap.ValueRO.Airborne || leap.ValueRO.Elapsed < SkillUtil.Cooldown(leap.ValueRO.Cooldown, stats.ValueRO.Value)) continue;
            bool waterWalking = SystemAPI.HasComponent<WaterWalking>(entity) && SystemAPI.IsComponentEnabled<WaterWalking>(entity);
            uint floorLayers = UnitMovement.GroundLayer | (waterWalking ? (uint)CollisionLayerHelper.Water : 0u);
            if (!TeleportSystem.TryFindLanding(world, collider.ValueRO, localTransform.ValueRO, entity, inputs.ValueRO.MousePosition, leap.ValueRO.Range,
                                               minWalkableNormalY, config.StepHeight, floorLayers, out var target))
                continue;

            var direction = target.xz - localTransform.ValueRO.Position.xz;
            if (math.lengthsq(direction) > 1e-4f) localTransform.ValueRW.Rotation = quaternion.LookRotationSafe(new float3(direction.x, 0f, direction.y), math.up());
            leap.ValueRW.Elapsed = 0f;
            leap.ValueRW.Airborne = true;
            leap.ValueRW.AirElapsed = 0f;
            leap.ValueRW.Start = localTransform.ValueRO.Position;
            leap.ValueRW.Target = target;
        }

        // Report cooldown and the jump (after SkillActivationSystem's defaults)
        foreach (var (leap, skillBuffer, stats) in SystemAPI.Query<RefRW<Leap>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            int index = -1;
            if (SkillUtil.FindSkill(skillBuffer, SkillType.Leap, ref index))
            {
                ref var skill = ref skillBuffer.ElementAt(index);
                SkillUtil.ApplyCooldownReduction(ref skill, ref leap.ValueRW.Elapsed);
                float cooldown = SkillUtil.Cooldown(leap.ValueRO.Cooldown, stats.ValueRO.Value);
                skill.State.CooldownDuration = cooldown;
                skill.State.CooldownRemaining = math.max(0f, cooldown - leap.ValueRO.Elapsed);
                skill.State.IsActive = leap.ValueRO.Airborne;
            }
        }
    }
}
