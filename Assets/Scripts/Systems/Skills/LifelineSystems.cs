using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// Lifeline while held: pays the start cost once, then drains resource and heals the ally nearest the cursor (within
/// Range; the caster itself counts) every TickInterval, through HealingInstance so healing effects like Overflow apply.
/// The target is picked again every frame, so the beam follows the cursor. While channeling the unit is Channeling,
/// turns toward the target (DisableTurning) and is slowed (LifelineSlowSystem). After FlamethrowerSystem, which is after
/// WhirlwindSystem: that system takes Channeling and DisableTurning off whenever it isn't spinning, so they're added back
/// here every frame.
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup))]
[UpdateAfter(typeof(FlamethrowerSystem))]
public partial class LifelineSystem : SystemBase
{
    EntityQuery _allies;
    BeginInitializationEntityCommandBufferSystem _commandBufferSystem;

    protected override void OnCreate()
    {
        _allies = Allies.Query(ref CheckedStateRef);
        _commandBufferSystem = World.GetExistingSystemManaged<BeginInitializationEntityCommandBufferSystem>();
        RequireForUpdate<MovementConfig>();
    }

    protected override void OnUpdate()
    {
        var commandBuffer = _commandBufferSystem.CreateCommandBuffer();
        var movementConfig = SystemAPI.GetSingleton<MovementConfig>();
        float deltaTime = SystemAPI.Time.DeltaTime;
        var heals = SystemAPI.GetBufferLookup<HealingInstance>();
        using var allies = _allies.ToEntityArray(Allocator.Temp);
        using var allyTransforms = _allies.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        using var allyHealths = _allies.ToComponentDataArray<Health>(Allocator.Temp);

        foreach (var (lifeline, localTransform, inputs, resource, resourceChanges, stats, entity) in
                 SystemAPI.Query<RefRW<Lifeline>, RefRW<LocalTransform>, RefRO<InputsData>, RefRO<Resource>, DynamicBuffer<ResourceChanger>, RefRO<CalculatedStats>>()
                          .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
        {
            ref var l = ref lifeline.ValueRW;
            var statBlock = stats.ValueRO.Value;
            bool held = SystemAPI.IsComponentEnabled<Lifeline>(entity);
            bool wasChanneling = l.Target != Entity.Null;

            // Starting costs the start cost on top of the first frame's drain; continuing only the drain
            float drain = SkillUtil.ChannelCost(l.ResourceCostPerSecond, statBlock) * deltaTime;
            float startCost = wasChanneling ? 0f : SkillUtil.ChannelCost(l.ResourceCost, statBlock);
            float available = resource.ValueRO.CurrentValue;
            bool channeling = held && available >= drain && SkillUtil.CanAfford(available - drain, startCost, stats.ValueRO);

            if (!channeling)
            {
                if (wasChanneling)
                {
                    commandBuffer.RemoveComponent<Channeling>(entity);
                    commandBuffer.RemoveComponent<DisableTurning>(entity);
                }
                l.Target = Entity.Null;
                continue;
            }

            var position = localTransform.ValueRO.Position;
            l.Target = Allies.NearestTo(inputs.ValueRO.MousePosition, entity, position, l.Range, allies, allyTransforms, allyHealths);
            if (!wasChanneling) l.Elapsed = l.TickInterval;  // The first heal lands right away

            commandBuffer.AddComponent<Channeling>(entity);
            commandBuffer.AddComponent<DisableTurning>(entity);
            resourceChanges.Add(new ResourceChanger{Value = -(drain + startCost)});

            // Face the one being healed (oneself: stay as is)
            var toTarget = SystemAPI.GetComponent<LocalTransform>(l.Target).Position - position;
            toTarget.y = 0f;
            if (math.lengthsq(toTarget) > 0.01f)
                localTransform.ValueRW.Rotation = Quaternion.RotateTowards(localTransform.ValueRO.Rotation, quaternion.LookRotationSafe(math.normalize(toTarget), math.up()), movementConfig.RotationSpeed * deltaTime);

            l.Elapsed += deltaTime;
            float interval = math.max(0.05f, l.TickInterval);
            bool healed = false;
            while (l.Elapsed >= interval)
            {
                l.Elapsed -= interval;
                if (!heals.HasBuffer(l.Target)) break;
                float perSecond = math.max(0f, l.HealPerSecond + l.HealPerSecondPerIntelligence * statBlock.Intelligence);
                heals[l.Target].Add(new HealingInstance{Value = perSecond * interval, Source = entity, Label = DamageLabel.Lifeline});
                healed = true;
            }
            if (healed && SystemAPI.HasBuffer<Skill>(entity)) SkillUtil.MarkUsed(SystemAPI.GetBuffer<Skill>(entity), SkillType.Lifeline);
        }
    }
}

/// <summary>Slows a unit while it channels Lifeline (from the previous frame's state).</summary>
[BurstCompile]
[UpdateInGroup(typeof(FlatStatsSystemGroup))]
public partial struct LifelineSlowSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (lifeline, stats) in SystemAPI.Query<RefRO<Lifeline>, RefRW<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            if (lifeline.ValueRO.Target != Entity.Null) stats.ValueRW.Value.MovementSpeed -= lifeline.ValueRO.Slow;
        }
    }
}
