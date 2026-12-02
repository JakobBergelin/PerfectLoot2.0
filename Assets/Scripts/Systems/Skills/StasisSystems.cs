using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>
/// Stasis: when off cooldown and affordable, puts the ally nearest the cursor (within Range; the caster itself counts) in
/// StasisBuff for Duration, scaled by the caster's BuffDuration. Cast on one already in stasis, it only restarts the timer.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SkillSystemGroup))]
public partial struct StasisSystem : ISystem
{
    EntityQuery _allies;

    public void OnCreate(ref SystemState state) => _allies = Allies.Query(ref state);

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var buffs = SystemAPI.GetComponentLookup<StasisBuff>();
        var healths = SystemAPI.GetComponentLookup<Health>(true);
        state.CompleteDependency();

        foreach (var (stasis, stats) in SystemAPI.Query<RefRW<Stasis>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
            stasis.ValueRW.Elapsed = math.min(stasis.ValueRO.Elapsed + deltaTime, SkillUtil.Cooldown(stasis.ValueRO.Cooldown, stats.ValueRO.Value));

        using var allies = _allies.ToEntityArray(Allocator.Temp);
        using var allyTransforms = _allies.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        using var allyHealths = _allies.ToComponentDataArray<Health>(Allocator.Temp);

        foreach (var (stasis, inputs, transform, resource, resourceChanges, skillBuffer, stats, entity) in
                 SystemAPI.Query<RefRW<Stasis>, RefRO<InputsData>, RefRO<LocalTransform>, RefRO<Resource>, DynamicBuffer<ResourceChanger>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            ref var s = ref stasis.ValueRW;
            if (s.Elapsed < SkillUtil.Cooldown(s.Cooldown, stats.ValueRO.Value)) continue;
            float cost = SkillUtil.Cost(s.ResourceCost, stats.ValueRO.Value);
            if (!SkillUtil.CanAfford(resource.ValueRO.CurrentValue, cost, stats.ValueRO)) continue;
            float duration = EffectApply.BuffDuration(s.Duration, stats.ValueRO.Value);
            if (duration <= 0f) continue;
            var target = Allies.NearestTo(inputs.ValueRO.MousePosition, entity, transform.ValueRO.Position, s.Range, allies, allyTransforms, allyHealths);
            if (!buffs.HasComponent(target) || !healths.HasComponent(target)) continue;

            s.Elapsed = 0f;
            s.Target = target;
            var buff = buffs.GetRefRW(target);
            if (!buffs.IsComponentEnabled(target))
            {
                float health = healths[target].CurrentValue;
                buff.ValueRW = new StasisBuff{Locked = health, Shown = health};
                buffs.SetComponentEnabled(target, true);
            }
            buff.ValueRW.TimeRemaining = buff.ValueRW.Duration = duration;
            buff.ValueRW.GainMultiplier = s.GainMultiplier;
            resourceChanges.Add(new ResourceChanger{Value = -cost});
            SkillUtil.MarkUsed(skillBuffer, SkillType.Stasis);
        }

        // Report cooldown (after SkillActivationSystem's defaults)
        foreach (var (stasis, skillBuffer, stats) in SystemAPI.Query<RefRW<Stasis>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            int index = -1;
            if (!SkillUtil.FindSkill(skillBuffer, SkillType.Stasis, ref index)) continue;
            ref var skill = ref skillBuffer.ElementAt(index);
            SkillUtil.ApplyCooldownReduction(ref skill, ref stasis.ValueRW.Elapsed);
            float cooldown = SkillUtil.Cooldown(stasis.ValueRO.Cooldown, stats.ValueRO.Value);
            skill.State.CooldownDuration = cooldown;
            skill.State.CooldownRemaining = math.max(0f, cooldown - stasis.ValueRO.Elapsed);
        }
    }
}

/// <summary>
/// Health in stasis (StasisBuff) doesn't move: three points in the frame fold whatever changed it since the last one
/// into Pending (gains times GainMultiplier) and set it back. During healing it shows Locked + Pending, so healing can
/// make up for damage held back even at full health.
/// </summary>
public static class StasisLock
{
    public static void Fold(ref StasisBuff stasis, in Health health)
    {
        float change = health.CurrentValue - stasis.Shown;
        stasis.Pending += change > 0f ? change * stasis.GainMultiplier : change;
    }

    public static void Show(ref StasisBuff stasis, ref Health health, float value)
    {
        stasis.Shown = value;
        health.CurrentValue = value;
    }
}

/// <summary>
/// After this frame's damage: holds it back, counts the stasis down, and at the end applies everything held back. Before
/// CheckDeathSystem, so what it held back can kill.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(DamageSystemGroup), OrderLast = true)]
[UpdateBefore(typeof(CheckDeathSystem))]
public partial struct StasisDamageSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var ended = new NativeList<Entity>(Allocator.Temp);
        foreach (var (stasis, health, entity) in SystemAPI.Query<RefRW<StasisBuff>, RefRW<Health>>().WithEntityAccess())
        {
            StasisLock.Fold(ref stasis.ValueRW, health.ValueRO);
            stasis.ValueRW.TimeRemaining -= deltaTime;
            if (stasis.ValueRO.TimeRemaining > 0f)
            {
                StasisLock.Show(ref stasis.ValueRW, ref health.ValueRW, stasis.ValueRO.Locked);
                continue;
            }
            // Above max health is clamped by ClampHealthSystem
            health.ValueRW.CurrentValue = stasis.ValueRO.Locked + stasis.ValueRO.Pending;
            ended.Add(entity);
        }
        foreach (var entity in ended) SystemAPI.SetComponentEnabled<StasisBuff>(entity, false);
    }
}

/// <summary>Before healing and regeneration: shows Locked + Pending (up to max health) so they heal from there.</summary>
[BurstCompile]
[UpdateInGroup(typeof(HealthAndResourceSystemGroup), OrderFirst = true)]
public partial struct StasisHealingStartSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (stasis, health) in SystemAPI.Query<RefRW<StasisBuff>, RefRW<Health>>())
        {
            StasisLock.Fold(ref stasis.ValueRW, health.ValueRO);
            StasisLock.Show(ref stasis.ValueRW, ref health.ValueRW, math.min(health.ValueRO.MaxValue, stasis.ValueRO.Locked + stasis.ValueRO.Pending));
        }
    }
}

/// <summary>After healing and regeneration: holds them back (multiplied) and shows Locked again.</summary>
[BurstCompile]
[UpdateInGroup(typeof(HealthAndResourceSystemGroup), OrderLast = true)]
[UpdateBefore(typeof(ClampHealthSystem))]
public partial struct StasisHealingEndSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (stasis, health) in SystemAPI.Query<RefRW<StasisBuff>, RefRW<Health>>())
        {
            StasisLock.Fold(ref stasis.ValueRW, health.ValueRO);
            StasisLock.Show(ref stasis.ValueRW, ref health.ValueRW, stasis.ValueRO.Locked);
        }
    }
}
