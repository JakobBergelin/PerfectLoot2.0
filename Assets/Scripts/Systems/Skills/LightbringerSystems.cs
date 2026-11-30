using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Lightbringer: when off cooldown, grants the Lightbringer buff (the sword of light) for Duration, scaled by
/// BuffDuration (restarting it). Reports the cooldown, and is active while the buff lasts. Every machine shows the
/// sword in the caster's hand (NetPlayerActions.Lightbringer, FormVisualSystem).
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup))]
[BurstCompile]
public partial struct LightbringerSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var buffs = SystemAPI.GetComponentLookup<LightbringerBuff>();
        state.CompleteDependency();  // The lookup is used here on the main thread; TimedEffectSystem ticks it in a job

        foreach (var (skill, stats) in SystemAPI.Query<RefRW<Lightbringer>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
            skill.ValueRW.Elapsed = math.min(skill.ValueRO.Elapsed + deltaTime, SkillUtil.Cooldown(skill.ValueRO.Cooldown, stats.ValueRO.Value));

        foreach (var (skill, skills, stats, entity) in SystemAPI.Query<RefRW<Lightbringer>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            ref var l = ref skill.ValueRW;
            if (l.Elapsed < SkillUtil.Cooldown(l.Cooldown, stats.ValueRO.Value) || !buffs.HasComponent(entity)) continue;
            // Buff duration of -100% or less: nothing to grant, so no cast
            float duration = EffectApply.BuffDuration(l.Duration, stats.ValueRO.Value);
            if (duration <= 0f) continue;

            l.Elapsed = 0f;
            buffs[entity] = new LightbringerBuff
            {
                WeaponDamage = l.WeaponDamage, WeaponDamagePerIntelligence = l.WeaponDamagePerIntelligence, WeaponDamageRange = l.WeaponDamageRange,
                TimeRemaining = duration, Duration = duration,
            };
            buffs.SetComponentEnabled(entity, true);
            SkillUtil.MarkUsed(skills, SkillType.Lightbringer);
        }

        foreach (var (skill, skills, stats, entity) in SystemAPI.Query<RefRW<Lightbringer>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>()
                     .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
        {
            int index = -1;
            if (!SkillUtil.FindSkill(skills, SkillType.Lightbringer, ref index)) continue;
            ref var s = ref skills.ElementAt(index);
            SkillUtil.ApplyCooldownReduction(ref s, ref skill.ValueRW.Elapsed);
            float cooldown = SkillUtil.Cooldown(skill.ValueRO.Cooldown, stats.ValueRO.Value);
            s.State.CooldownDuration = cooldown;
            s.State.CooldownRemaining = math.max(0f, cooldown - skill.ValueRO.Elapsed);
            s.State.IsActive = buffs.HasComponent(entity) && buffs.IsComponentEnabled(entity);
        }
    }
}

/// <summary>
/// While the Lightbringer buff is active: the sword's weapon damage (WeaponDamage + WeaponDamagePerIntelligence ×
/// Intelligence, ± WeaponDamageRange of it) replaces the weapon's, and Melee Physical skills deal Lightning
/// (StatBlock.ConvertsMelee). After the flat stats, so it reads the final Intelligence.
/// </summary>
[UpdateInGroup(typeof(DerivedStatsSystemGroup))]
[BurstCompile]
public partial struct LightbringerStatsSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (buff, stats) in SystemAPI.Query<RefRO<LightbringerBuff>, RefRW<CalculatedStats>>())
        {
            ref var s = ref stats.ValueRW.Value;
            var b = buff.ValueRO;
            float damage = math.max(0f, b.WeaponDamage + b.WeaponDamagePerIntelligence * s.Intelligence);
            s.WeaponDamage = damage;
            s.WeaponDamageRange = damage * b.WeaponDamageRange;
            s.ConvertsMelee = true;
            s.ConvertMeleeTo = DamageType.Lightning;
        }
    }
}
