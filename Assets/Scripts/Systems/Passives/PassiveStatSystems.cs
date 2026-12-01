using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// The passives that only add stats: Alacrity, Fleet Foot, Prowl (out of combat only), Ricochet, Glass Cannon's damage,
/// Lingering Grace, Steadfast's armor and Bloodletting's health and life on hit.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(FlatStatsSystemGroup))]
public partial struct PassiveStatsSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (alacrity, stats) in SystemAPI.Query<RefRO<Alacrity>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.CooldownReduction = StatBlock.Stack(stats.ValueRO.Value.CooldownReduction, alacrity.ValueRO.CooldownReduction);

        foreach (var (fleetFoot, stats) in SystemAPI.Query<RefRO<FleetFoot>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.MovementSpeed += fleetFoot.ValueRO.MovementSpeed;

        double now = SystemAPI.Time.ElapsedTime;
        foreach (var (prowl, combat, stats) in SystemAPI.Query<RefRO<Prowl>, RefRO<CombatTimer>, RefRW<CalculatedStats>>())
            if (combat.ValueRO.IsOutOfCombat(now)) stats.ValueRW.Value.MovementSpeed += prowl.ValueRO.MovementSpeed;

        foreach (var (ricochet, stats) in SystemAPI.Query<RefRO<Ricochet>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.Bounces += ricochet.ValueRO.Bounces;

        foreach (var (glassCannon, stats) in SystemAPI.Query<RefRO<GlassCannon>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.Damage += glassCannon.ValueRO.DamageBonus;

        // Costs go up: a negative cost reduction, stacked like the affix
        foreach (var (grace, stats) in SystemAPI.Query<RefRO<LingeringGrace>, RefRW<CalculatedStats>>())
        {
            stats.ValueRW.Value.BuffDuration += grace.ValueRO.BuffDuration;
            stats.ValueRW.Value.ResourceCostReduction = StatBlock.Stack(stats.ValueRO.Value.ResourceCostReduction, -grace.ValueRO.CostIncrease);
        }

        foreach (var (steadfast, stats) in SystemAPI.Query<RefRO<Steadfast>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.Armor -= steadfast.ValueRO.ArmorPenalty;

        foreach (var (bloodletting, stats) in SystemAPI.Query<RefRO<Bloodletting>, RefRW<CalculatedStats>>())
        {
            stats.ValueRW.Value.Health += bloodletting.ValueRO.Health;
            stats.ValueRW.Value.LifeOnHit += bloodletting.ValueRO.LifeOnHit;
        }
    }
}

/// <summary>
/// The passives that turn other stats into stats, after all flat ones: Expanse (area from Intelligence), Brawn (health
/// from Strength) and Long Reach (more reach; without a weapon, on top of the unarmed reach).
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(DerivedStatsSystemGroup))]
public partial struct PassiveDerivedStatsSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<CombatConfig>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (expanse, stats) in SystemAPI.Query<RefRO<Expanse>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.AreaOfEffect += math.max(0f, stats.ValueRO.Value.Intelligence) * expanse.ValueRO.AreaPerIntelligence;

        foreach (var (brawn, stats) in SystemAPI.Query<RefRO<Brawn>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.Health += math.max(0f, stats.ValueRO.Value.Strength) * brawn.ValueRO.HealthPerStrength;

        float unarmed = SystemAPI.GetSingleton<CombatConfig>().UnarmedWeaponReach;
        foreach (var (longReach, stats) in SystemAPI.Query<RefRO<LongReach>, RefRW<CalculatedStats>>())
        {
            ref var s = ref stats.ValueRW.Value;
            if (s.WeaponReach <= 0f) s.WeaponReach = unarmed;
            s.WeaponReach += longReach.ValueRO.WeaponReach;
        }
    }
}

/// <summary>Steady Pulse: health regeneration is its own, whatever else the stats and effects (poison too) say.</summary>
[BurstCompile]
[UpdateInGroup(typeof(FinalizeStatsSystemGroup))]
[UpdateAfter(typeof(PoisonedRegenerationSystem))]
public partial struct SteadyPulseRegenerationSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (pulse, regeneration) in SystemAPI.Query<RefRO<SteadyPulse>, RefRW<HealthRegeneration>>())
            regeneration.ValueRW.Value = pulse.ValueRO.HealthRegeneration;
    }
}
