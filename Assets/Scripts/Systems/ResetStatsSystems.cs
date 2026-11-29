using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;


[UpdateInGroup(typeof(CalculateStatsSystemGroup), OrderFirst = true)]
[BurstCompile]
partial struct ResetStatsSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (calculatedStats, baseStats) in SystemAPI.Query<RefRW<CalculatedStats>, RefRO<BaseStats>>())
        {
            calculatedStats.ValueRW.Value = baseStats.ValueRO.Value;
            calculatedStats.ValueRW.PierceOnCrit = false;
            calculatedStats.ValueRW.AlwaysAffordableCost = 0.0f;
            calculatedStats.ValueRW.CooldownDamage = 0.0f;
        }
        foreach (var armor in SystemAPI.Query<RefRW<Armor>>())
        {
            armor.ValueRW.PhysicalResistanceMultiplier = 0.0f;
        }
        foreach (var health in SystemAPI.Query<RefRW<Health>>())
        {
            health.ValueRW.MaxHealthMultiplier = 0.0f;
        }
        foreach (var healthRegeneration in SystemAPI.Query<RefRW<HealthRegeneration>>())
        {
            healthRegeneration.ValueRW.Multiplier = 0.0f;
        }
        foreach (var resource in SystemAPI.Query<RefRW<Resource>>())
        {
            resource.ValueRW.RegenerationMultiplier = 0.0f;
        }
    }
}

[UpdateInGroup(typeof(FlatStatsSystemGroup))]
[BurstCompile]
partial struct ApplyEquipmentStatsSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (calculatedStats, equipmentStats) in SystemAPI.Query<RefRW<CalculatedStats>, RefRO<EquipmentStats>>())
        {
            calculatedStats.ValueRW.Value.Add(equipmentStats.ValueRO.Value);
        }
    }
}

[UpdateInGroup(typeof(FinalizeStatsSystemGroup))]
[BurstCompile]
partial struct FinalizeStatsSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<CombatConfig>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var combatConfig = SystemAPI.GetSingleton<CombatConfig>();

        // No weapon equipped: fall back to unarmed reach
        foreach (var stats in SystemAPI.Query<RefRW<CalculatedStats>>())
        {
            if (stats.ValueRO.Value.WeaponReach <= 0f)
                stats.ValueRW.Value.WeaponReach = combatConfig.UnarmedWeaponReach;

            // Weapon cooldown scales the time between attacks, so it divides the attack rate (no weapon: unchanged)
            if (stats.ValueRO.Value.WeaponCooldown <= 0f)
                stats.ValueRW.Value.WeaponCooldown = 1f;
            stats.ValueRW.Value.AttackSpeed /= stats.ValueRO.Value.WeaponCooldown;
        }

        foreach (var (armor, stats) in SystemAPI.Query<RefRW<Armor>, RefRO<CalculatedStats>>())
        {
            armor.ValueRW.Value = stats.ValueRO.Value.Armor;
            // Mitigation = Armor / (Armor + ArmorConstant): ArmorConstant armor gives 50%. The multiplier (Golem) scales the armor value.
            // Armor is the only physical defense, so its mitigation is the final physical resistance (CalculateDamageSystem
            // recalculates it for attackers with ArmorPierce)
            armor.ValueRW.PhysicalResistance = CombatConfig.PhysicalResistance(armor.ValueRO.Value, armor.ValueRO.PhysicalResistanceMultiplier, 0f, combatConfig.ArmorConstant);
        }

        foreach (var (movementSpeed, stats) in SystemAPI.Query<RefRW<MovementSpeed>, RefRO<CalculatedStats>>())
        {
            movementSpeed.ValueRW.Value = stats.ValueRO.Value.MovementSpeed;
        }

        foreach (var (health, stats) in SystemAPI.Query<RefRW<Health>, RefRO<CalculatedStats>>())
        {
            health.ValueRW.MaxValue = stats.ValueRO.Value.Health * (1.0f + health.ValueRO.MaxHealthMultiplier);
        }

        // Out of combat (CombatTimer), the out-of-combat regeneration adds to the regeneration before its multiplier
        double now = SystemAPI.Time.ElapsedTime;
        var combatTimers = SystemAPI.GetComponentLookup<CombatTimer>(true);
        foreach (var (healthRegeneration, stats, entity) in SystemAPI.Query<RefRW<HealthRegeneration>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            float regeneration = stats.ValueRO.Value.HealthRegeneration;
            if (combatTimers.HasComponent(entity) && combatTimers[entity].IsOutOfCombat(now)) regeneration += stats.ValueRO.Value.OutOfCombatHealthRegeneration;
            healthRegeneration.ValueRW.Value = regeneration * (1.0f + healthRegeneration.ValueRO.Multiplier);
        }

        foreach (var (resource, stats, entity) in SystemAPI.Query<RefRW<Resource>, RefRO<CalculatedStats>>().WithEntityAccess())
        {
            float regeneration = stats.ValueRO.Value.ResourceRegeneration;
            if (combatTimers.HasComponent(entity) && combatTimers[entity].IsOutOfCombat(now)) regeneration += stats.ValueRO.Value.OutOfCombatResourceRegeneration;
            resource.ValueRW.MaxValue = stats.ValueRO.Value.Resource;
            resource.ValueRW.Regeneration = regeneration * (1.0f + resource.ValueRO.RegenerationMultiplier);
        }
    }
}
