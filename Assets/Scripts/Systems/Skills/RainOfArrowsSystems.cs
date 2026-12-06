using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>
/// Rain of Arrows: once the caster faces the cursor, is off cooldown and can pay, it shoots up and lays ArrowCount
/// ArrowRainStrikes over a FieldSize square (scaled by area of effect) centred on the cursor, at most Range away. The
/// arrows sit in rows across the aim, a little jittered so the field is covered evenly; the nearest row lands after Delay
/// and the farthest SweepTime later, so the rain sweeps away from the caster. Each arrow rolls its own weapon damage.
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup))]
[BurstCompile]
public partial struct RainOfArrowsSystem : ISystem
{
    uint _frame;

    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<RainOfArrows>();
        state.RequireForUpdate<MovementConfig>();
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var random = Random.CreateFromIndex(_frame++);
        var movementConfig = SystemAPI.GetSingleton<MovementConfig>();
        var commandBuffer = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);

        foreach (var (rain, stats) in SystemAPI.Query<RefRW<RainOfArrows>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
            rain.ValueRW.Elapsed = math.min(rain.ValueRO.Elapsed + deltaTime, SkillUtil.Cooldown(rain.ValueRO.Cooldown, stats.ValueRO.Value));

        var resourceChanges = SystemAPI.GetBufferLookup<ResourceChanger>();
        var skillBuffers = SystemAPI.GetBufferLookup<Skill>();
        foreach (var (rain, localTransform, desiredDirection, inputs, resource, stats, entity) in
                 SystemAPI.Query<RefRW<RainOfArrows>, RefRW<LocalTransform>, RefRO<DesiredDirection>, RefRO<InputsData>, RefRO<Resource>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            bool facing = SkillUtil.TurnToward(ref localTransform.ValueRW, desiredDirection.ValueRO, movementConfig, deltaTime);
            ref var r = ref rain.ValueRW;
            var s = stats.ValueRO.Value;
            if (r.Elapsed < SkillUtil.Cooldown(r.Cooldown, s)) continue;
            float cost = SkillUtil.Cost(r.ResourceCost, s);
            if (!SkillUtil.CanAfford(resource.ValueRO.CurrentValue, cost, stats.ValueRO) || !facing) continue;

            // The field's centre: the cursor, at most Range away on the ground plane, at the caster's height
            var origin = localTransform.ValueRO.Position;
            var target = inputs.ValueRO.MousePosition;
            var offset = new float2(target.x - origin.x, target.z - origin.z);
            float distance = math.length(offset);
            if (distance > r.Range) offset *= r.Range / distance;
            var forward = distance > 0.01f ? math.normalize(offset) : math.normalizesafe(math.forward(localTransform.ValueRO.Rotation).xz, new float2(0f, 1f));
            var right = new float2(forward.y, -forward.x);
            var centre = origin.xz + offset;

            float side = r.FieldSize * s.AreaMultiplier;
            int count = math.max(1, r.ArrowCount);
            int rows = math.max(1, (int)math.round(math.sqrt(count)));
            float rowDepth = side / rows;
            int placed = 0;
            for (int row = 0; row < rows; row++)
            {
                int inRow = count * (row + 1) / rows - placed;  // Spread evenly: 50 in 7 rows is 7 or 8 a row
                float columnWidth = side / math.max(1, inRow);
                float rowOffset = (row + 0.5f) * rowDepth - side * 0.5f;
                float landing = r.Delay + (rows > 1 ? r.SweepTime * row / (rows - 1) : 0f);
                for (int column = 0; column < inRow; column++)
                {
                    float columnOffset = (column + 0.5f) * columnWidth - side * 0.5f;
                    var jitter = random.NextFloat2(-0.3f, 0.3f) * new float2(rowDepth, columnWidth);
                    var spot = centre + forward * (rowOffset + jitter.x) + right * (columnOffset + jitter.y);
                    float weaponDamage = s.WeaponDamage + random.NextFloat(-s.WeaponDamageRange, s.WeaponDamageRange);

                    var strike = commandBuffer.CreateEntity();
                    commandBuffer.AddComponent(strike, LocalTransform.FromPosition(new float3(spot.x, origin.y, spot.y)));
                    commandBuffer.AddComponent(strike, new ArrowRainStrike
                    {
                        Delay = landing + random.NextFloat(0f, 0.08f),
                        Damage = math.max(0f, weaponDamage * r.WeaponDamageMultiplier),
                        Radius = r.ArrowRadius,
                        Direction = new float3(forward.x, 0f, forward.y),
                    });
                    commandBuffer.AddComponent(strike, new Source { Entity = entity });
                }
                placed += inRow;
            }

            r.Elapsed = 0f;
            if (resourceChanges.HasBuffer(entity)) resourceChanges[entity].Add(new ResourceChanger { Value = -cost });
            if (skillBuffers.HasBuffer(entity)) SkillUtil.MarkUsed(skillBuffers[entity], SkillType.RainOfArrows);
        }

        // Report cooldown (after SkillActivationSystem's defaults)
        foreach (var (rain, skills, stats) in SystemAPI.Query<RefRW<RainOfArrows>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            int index = -1;
            if (!SkillUtil.FindSkill(skills, SkillType.RainOfArrows, ref index)) continue;
            ref var skill = ref skills.ElementAt(index);
            SkillUtil.ApplyCooldownReduction(ref skill, ref rain.ValueRW.Elapsed);
            float cooldown = SkillUtil.Cooldown(rain.ValueRO.Cooldown, stats.ValueRO.Value);
            skill.State.CooldownDuration = cooldown;
            skill.State.CooldownRemaining = math.max(0f, cooldown - rain.ValueRO.Elapsed);
        }
    }
}

/// <summary>
/// Falling Rain of Arrows arrows: counts each one's Delay down; when it lands it becomes a one-frame physical attack where
/// it is (its source's stats apply then, InitializeFromSource, which also scales its radius). One whose source is gone
/// just disappears.
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup))]
[BurstCompile]
public partial struct ArrowRainStrikeSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<ArrowRainStrike>();
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var commandBuffer = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);
        var sourceStats = SystemAPI.GetComponentLookup<CalculatedStats>(true);

        foreach (var (strike, source, entity) in SystemAPI.Query<RefRW<ArrowRainStrike>, RefRO<Source>>().WithNone<DestroyWithChildren>().WithEntityAccess())
        {
            strike.ValueRW.Delay -= deltaTime;
            var a = strike.ValueRO;
            if (a.Delay > 0f) continue;

            commandBuffer.RemoveComponent<ArrowRainStrike>(entity);
            commandBuffer.AddComponent(entity, new DestroyWithChildren());   // A single-frame hit
            if (!sourceStats.HasComponent(source.ValueRO.Entity)) continue;
            commandBuffer.AddComponent(entity, new Attack { Origin = DamageLabel.RainOfArrows, Damage = a.Damage, Type = DamageType.Physical, Radius = a.Radius, DamageHierarchy = DamageHierarchy.Main });
            commandBuffer.AddComponent(entity, new AttackTarget { TargetType = TargetType.Enemy });
            commandBuffer.AddComponent(entity, new InitializeFromSource());
        }
    }
}
