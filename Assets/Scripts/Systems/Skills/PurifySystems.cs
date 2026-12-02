using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>
/// Purify: when off cooldown and held, takes Burning, Poisoned and Bleeding off the caster and every living ally within
/// Radius (scaled by the caster's area of effect).
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SkillSystemGroup))]
public partial struct PurifySystem : ISystem
{
    EntityQuery _allies;

    public void OnCreate(ref SystemState state) => _allies = Allies.Query(ref state);

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        foreach (var (purify, stats) in SystemAPI.Query<RefRW<Purify>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
            purify.ValueRW.Elapsed = math.min(purify.ValueRO.Elapsed + deltaTime, SkillUtil.Cooldown(purify.ValueRO.Cooldown, stats.ValueRO.Value));

        var bleeds = SystemAPI.GetBufferLookup<BleedInstance>();
        var burns = SystemAPI.GetBufferLookup<BurnInstance>();
        var bleeding = SystemAPI.GetComponentLookup<Bleeding>();
        var burning = SystemAPI.GetComponentLookup<Burning>();
        var poisoned = SystemAPI.GetComponentLookup<Poisoned>();
        state.CompleteDependency();

        using var allies = _allies.ToEntityArray(Allocator.Temp);
        using var allyTransforms = _allies.ToComponentDataArray<LocalTransform>(Allocator.Temp);

        foreach (var (purify, transform, skillBuffer, stats, entity) in
                 SystemAPI.Query<RefRW<Purify>, RefRO<LocalTransform>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            ref var p = ref purify.ValueRW;
            if (p.Elapsed < SkillUtil.Cooldown(p.Cooldown, stats.ValueRO.Value)) continue;

            float radius = p.Radius * stats.ValueRO.Value.AreaMultiplier;
            var origin = transform.ValueRO.Position;
            Cleanse(entity, bleeds, burns, bleeding, burning, poisoned);
            for (int i = 0; i < allies.Length; i++)
                if (allies[i] != entity && math.distancesq(allyTransforms[i].Position.xz, origin.xz) <= radius * radius)
                    Cleanse(allies[i], bleeds, burns, bleeding, burning, poisoned);

            p.Elapsed = 0f;
            SkillUtil.MarkUsed(skillBuffer, SkillType.Purify);
        }

        // Report cooldown (after SkillActivationSystem's defaults)
        foreach (var (purify, skillBuffer, stats) in SystemAPI.Query<RefRW<Purify>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            int index = -1;
            if (!SkillUtil.FindSkill(skillBuffer, SkillType.Purify, ref index)) continue;
            ref var skill = ref skillBuffer.ElementAt(index);
            SkillUtil.ApplyCooldownReduction(ref skill, ref purify.ValueRW.Elapsed);
            float cooldown = SkillUtil.Cooldown(purify.ValueRO.Cooldown, stats.ValueRO.Value);
            skill.State.CooldownDuration = cooldown;
            skill.State.CooldownRemaining = math.max(0f, cooldown - purify.ValueRO.Elapsed);
        }
    }

    static void Cleanse(Entity unit, BufferLookup<BleedInstance> bleeds, BufferLookup<BurnInstance> burns,
                        ComponentLookup<Bleeding> bleeding, ComponentLookup<Burning> burning, ComponentLookup<Poisoned> poisoned)
    {
        if (bleeds.HasBuffer(unit)) bleeds[unit].Clear();
        if (burns.HasBuffer(unit)) burns[unit].Clear();
        if (bleeding.HasComponent(unit)) bleeding.SetComponentEnabled(unit, false);
        if (burning.HasComponent(unit)) burning.SetComponentEnabled(unit, false);
        if (poisoned.HasComponent(unit)) poisoned.SetComponentEnabled(unit, false);
    }
}
