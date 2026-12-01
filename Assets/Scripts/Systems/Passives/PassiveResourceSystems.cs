using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Surplus and Slipstream: resource for every use this frame of a skill tagged Generator (Surplus) or Mobility
/// (Slipstream). Like Energy's resource on skill use, after the skills.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(HealthAndResourceSystemGroup))]
public partial struct SkillUseResourceSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (surplus, resourceChanges, skills) in SystemAPI.Query<RefRO<Surplus>, DynamicBuffer<ResourceChanger>, DynamicBuffer<Skill>>())
            foreach (var skill in skills)
                if (skill.events.OnUsed && (skill.Tags & SkillTags.Generator) != 0)
                    resourceChanges.Add(new ResourceChanger { Value = surplus.ValueRO.ResourcePerUse });

        foreach (var (slipstream, resourceChanges, skills) in SystemAPI.Query<RefRO<Slipstream>, DynamicBuffer<ResourceChanger>, DynamicBuffer<Skill>>())
            foreach (var skill in skills)
                if (skill.events.OnUsed && (skill.Tags & SkillTags.Mobility) != 0)
                    resourceChanges.Add(new ResourceChanger { Value = slipstream.ValueRO.ResourcePerUse });
    }
}

/// <summary>
/// Transfusion: resource spent on skills this frame heals the wearer for HealPerResource of it. Last of the skills, where
/// the negative ResourceChangers are this frame's skill costs (as Recharge counts them).
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SkillSystemGroup), OrderLast = true)]
public partial struct TransfusionSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<Transfusion>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (transfusion, resourceChanges, healing, entity) in
                 SystemAPI.Query<RefRO<Transfusion>, DynamicBuffer<ResourceChanger>, DynamicBuffer<HealingInstance>>().WithEntityAccess())
        {
            float spent = 0f;
            foreach (var change in resourceChanges)
                if (change.Value < 0f) spent -= change.Value;
            if (spent > 0f)
                healing.Add(new HealingInstance { Value = spent * transfusion.ValueRO.HealPerResource, Source = entity, Label = DamageLabel.Transfusion });
        }
    }
}

/// <summary>Steady Pulse: no healing lands on the wearer; only its fixed regeneration (SteadyPulseRegenerationSystem) restores health.</summary>
[BurstCompile]
[UpdateInGroup(typeof(HealthAndResourceSystemGroup))]
[UpdateBefore(typeof(ApplyHealingSystem))]
public partial struct SteadyPulseHealingSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<SteadyPulse>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var healing in SystemAPI.Query<DynamicBuffer<HealingInstance>>().WithAll<SteadyPulse>())
            healing.Clear();
    }
}

/// <summary>Bloodletting: the wearer loses HealthLossPerSecond, never below 1 health (it can't kill).</summary>
[BurstCompile]
[UpdateInGroup(typeof(HealthAndResourceSystemGroup))]
public partial struct BloodlettingSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<Bloodletting>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        foreach (var (bloodletting, health) in SystemAPI.Query<RefRO<Bloodletting>, RefRW<Health>>())
        {
            float current = health.ValueRO.CurrentValue;
            if (current <= 1f) continue;
            health.ValueRW.CurrentValue = math.max(1f, current - bloodletting.ValueRO.HealthLossPerSecond * deltaTime);
        }
    }
}
