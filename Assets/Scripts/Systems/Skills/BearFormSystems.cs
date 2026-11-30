using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Bear Form: when off cooldown, grants the Bear Form buff for Duration, scaled by BuffDuration (restarting it). Starting
/// the form raises max and current health by Health together, so the bear starts as healthy as you were. Reports the
/// cooldown, and is active while the buff lasts. Every machine shows the bear (NetPlayerActions.Bear, FormVisualSystem).
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup))]
[BurstCompile]
public partial struct BearFormSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var buffs = SystemAPI.GetComponentLookup<BearFormBuff>();
        state.CompleteDependency();  // The lookup is used here on the main thread; TimedEffectSystem ticks it in a job

        foreach (var (form, stats) in SystemAPI.Query<RefRW<BearForm>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
            form.ValueRW.Elapsed = math.min(form.ValueRO.Elapsed + deltaTime, SkillUtil.Cooldown(form.ValueRO.Cooldown, stats.ValueRO.Value));

        foreach (var (form, health, skills, stats, entity) in
                 SystemAPI.Query<RefRW<BearForm>, RefRW<Health>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            ref var f = ref form.ValueRW;
            if (f.Elapsed < SkillUtil.Cooldown(f.Cooldown, stats.ValueRO.Value) || !buffs.HasComponent(entity)) continue;
            // Buff duration of -100% or less: nothing to grant, so no cast
            float duration = EffectApply.BuffDuration(f.Duration, stats.ValueRO.Value);
            if (duration <= 0f) continue;

            f.Elapsed = 0f;
            // A new form brings its health along; a recast while still a bear only restarts the timer
            if (!buffs.IsComponentEnabled(entity))
            {
                health.ValueRW.MaxValue += f.Health;
                health.ValueRW.CurrentValue += f.Health;
            }
            buffs[entity] = new BearFormBuff { Health = f.Health, Armor = f.Armor, MovementSpeed = f.MovementSpeed, Knockback = f.Knockback, TimeRemaining = duration, Duration = duration };
            buffs.SetComponentEnabled(entity, true);
            SkillUtil.MarkUsed(skills, SkillType.BearForm);
        }

        foreach (var (form, skills, stats, entity) in SystemAPI.Query<RefRW<BearForm>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>()
                     .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
        {
            int index = -1;
            if (!SkillUtil.FindSkill(skills, SkillType.BearForm, ref index)) continue;
            ref var skill = ref skills.ElementAt(index);
            SkillUtil.ApplyCooldownReduction(ref skill, ref form.ValueRW.Elapsed);
            float cooldown = SkillUtil.Cooldown(form.ValueRO.Cooldown, stats.ValueRO.Value);
            skill.State.CooldownDuration = cooldown;
            skill.State.CooldownRemaining = math.max(0f, cooldown - form.ValueRO.Elapsed);
            skill.State.IsActive = buffs.HasComponent(entity) && buffs.IsComponentEnabled(entity);
        }
    }
}

/// <summary>Adds the Bear Form buff's health, armor, movement speed and knockback while it is active.</summary>
[UpdateInGroup(typeof(FlatStatsSystemGroup))]
[BurstCompile]
public partial struct BearFormStatsSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (buff, stats) in SystemAPI.Query<RefRO<BearFormBuff>, RefRW<CalculatedStats>>())
        {
            stats.ValueRW.Value.Health += buff.ValueRO.Health;
            stats.ValueRW.Value.Armor += buff.ValueRO.Armor;
            stats.ValueRW.Value.MovementSpeed += buff.ValueRO.MovementSpeed;
            stats.ValueRW.Value.Knockback += buff.ValueRO.Knockback;
        }
    }
}

/// <summary>Bear Form: hits on a bear don't push it. Between working out the damage and dealing it (which applies the push), like Unstoppable.</summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateAfter(typeof(CalculateDamageSystem))]
[UpdateBefore(typeof(DamagingSystem))]
[BurstCompile]
public partial struct BearFormKnockbackSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var taken in SystemAPI.Query<DynamicBuffer<CalculatedDamageInstance>>().WithAll<BearFormBuff>())
            for (int i = 0; i < taken.Length; i++) taken.ElementAt(i).HitForce = 0f;
    }
}
