using Unity.Burst;
using Unity.Entities;

/// <summary>
/// Salaz Locket: every main Physical hit landed by a wearer (its own, not a companion's) also deals PoisonDamage poison
/// damage, scaled by the wearer's Poison damage %. It's a sub-hit, so the target's poison resistance applies but it can't
/// be dodged or blocked, never crits and doesn't count as another hit for on-hit effects (Life and Resource on Hit). It
/// poisons the target like a poison hit would. Bleed ticks are sub-hits, so they add nothing. Runs once every hit of
/// the frame is in, before the damage is worked out.
/// </summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateBefore(typeof(CalculateDamageSystem))]
[BurstCompile]
public partial struct SalazVenomHitSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<SalazVenom>();
        state.RequireForUpdate<StatusEffectConfig>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var venoms = SystemAPI.GetComponentLookup<SalazVenom>(true);
        var stats = SystemAPI.GetComponentLookup<CalculatedStats>(true);
        var poisoned = SystemAPI.GetComponentLookup<Poisoned>();
        var config = SystemAPI.GetSingleton<StatusEffectConfig>();

        foreach (var (damage, target) in SystemAPI.Query<DynamicBuffer<DamageInstance>>().WithEntityAccess())
        {
            int count = damage.Length;   // Only the hits that were there: not the poison hits added below
            for (int i = 0; i < count; i++)
            {
                var hit = damage[i];
                if (hit.Hierarchy != DamageHierarchy.Main || hit.Type != DamageType.Physical || hit.Origin.Unit != Entity.Null) continue;
                if (!venoms.HasComponent(hit.Source) || !stats.HasComponent(hit.Source)) continue;

                float amount = venoms[hit.Source].PoisonDamage * stats[hit.Source].Value.DamageMultiplier(DamageType.Poison);
                damage.Add(new DamageInstance { Damage = amount, Type = DamageType.Poison, Hierarchy = DamageHierarchy.Sub, Source = hit.Source, Origin = DamageLabel.SalazLocket });
                if (poisoned.HasComponent(target)) Poison(poisoned, target, config, hit.Source);
            }
        }
    }

    // Refreshes Poisoned on target, as a poison hit does (DamagingSystem)
    public static void Poison(ComponentLookup<Poisoned> poisoned, Entity target, in StatusEffectConfig config, Entity source)
    {
        var poison = EffectApply.Refresh(poisoned, target, config.PoisonDuration);
        poison.ValueRW.DamagePerSecond = config.PoisonDamagePerSecond;
        poison.ValueRW.Source = source;
    }
}

/// <summary>Salaz Locket: its wearer is always Poisoned (its own poison resistance applies to the ticks).</summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateBefore(typeof(CalculateDamageSystem))]
[BurstCompile]
public partial struct SalazVenomSelfPoisonSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<SalazVenom>();
        state.RequireForUpdate<StatusEffectConfig>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var poisoned = SystemAPI.GetComponentLookup<Poisoned>();
        var config = SystemAPI.GetSingleton<StatusEffectConfig>();
        foreach (var (_, entity) in SystemAPI.Query<RefRO<SalazVenom>>().WithEntityAccess())
            if (poisoned.HasComponent(entity)) SalazVenomHitSystem.Poison(poisoned, entity, config, Entity.Null);   // No source: not damage done by anyone
    }
}
