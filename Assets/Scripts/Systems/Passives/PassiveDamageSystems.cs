using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

// Passives that change a hit's damage after it is worked out and before it is dealt (like Brittle), and the ones that
// react to this frame's blocks and deaths.

/// <summary>Glass Cannon: every hit on the wearer deals DamageTaken more, damage over time included.</summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateAfter(typeof(CalculateDamageSystem))]
[UpdateBefore(typeof(DamagingSystem))]
[BurstCompile]
public partial struct GlassCannonDamageSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<GlassCannon>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (glassCannon, taken) in SystemAPI.Query<RefRO<GlassCannon>, DynamicBuffer<CalculatedDamageInstance>>())
            for (int i = 0; i < taken.Length; i++)
                taken.ElementAt(i).Damage *= 1f + glassCannon.ValueRO.DamageTaken;
    }
}

/// <summary>Elemental Ward: cold, fire, lightning and poison hits on the wearer deal DamageReduction less.</summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateAfter(typeof(CalculateDamageSystem))]
[UpdateBefore(typeof(DamagingSystem))]
[BurstCompile]
public partial struct ElementalWardDamageSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<ElementalWard>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (ward, taken) in SystemAPI.Query<RefRO<ElementalWard>, DynamicBuffer<CalculatedDamageInstance>>())
            for (int i = 0; i < taken.Length; i++)
            {
                ref var instance = ref taken.ElementAt(i);
                if (instance.Type != DamageType.Physical) instance.Damage *= math.max(0f, 1f - ward.ValueRO.DamageReduction);
            }
    }
}

/// <summary>Executioner: the wearer's hits on enemies below HealthThreshold of their max health deal DamageBonus more.</summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateAfter(typeof(CalculateDamageSystem))]
[UpdateBefore(typeof(DamagingSystem))]
[BurstCompile]
public partial struct ExecutionerDamageSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<Executioner>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var executioners = SystemAPI.GetComponentLookup<Executioner>(true);
        foreach (var (health, taken) in SystemAPI.Query<RefRO<Health>, DynamicBuffer<CalculatedDamageInstance>>().WithAll<Enemy>())
        {
            float share = health.ValueRO.MaxValue > 0f ? health.ValueRO.CurrentValue / health.ValueRO.MaxValue : 1f;
            for (int i = 0; i < taken.Length; i++)
            {
                ref var instance = ref taken.ElementAt(i);
                if (instance.Damage <= 0f || !executioners.HasComponent(instance.Source)) continue;
                var executioner = executioners[instance.Source];
                if (share < executioner.HealthThreshold) instance.Damage *= 1f + executioner.DamageBonus;
            }
        }
    }
}

/// <summary>Giant Slayer: the wearer's hits on dungeon bosses deal DamageBonus more.</summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateAfter(typeof(CalculateDamageSystem))]
[UpdateBefore(typeof(DamagingSystem))]
[BurstCompile]
public partial struct GiantSlayerDamageSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<GiantSlayer>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var slayers = SystemAPI.GetComponentLookup<GiantSlayer>(true);
        foreach (var taken in SystemAPI.Query<DynamicBuffer<CalculatedDamageInstance>>().WithAll<DungeonBoss>())
            for (int i = 0; i < taken.Length; i++)
            {
                ref var instance = ref taken.ElementAt(i);
                if (instance.Damage > 0f && slayers.HasComponent(instance.Source))
                    instance.Damage *= 1f + slayers[instance.Source].DamageBonus;
            }
    }
}

/// <summary>Retaliation: every hit the wearer blocked this frame gives ResourcePerBlock resource. After the blocks are counted.</summary>
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateAfter(typeof(CalculateDamageSystem))]
[BurstCompile]
public partial struct RetaliationSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<Retaliation>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (retaliation, avoided, resourceChanges) in SystemAPI.Query<RefRO<Retaliation>, RefRO<HitsAvoided>, DynamicBuffer<ResourceChanger>>())
            if (avoided.ValueRO.Blocks > 0)
                resourceChanges.Add(new ResourceChanger { Value = avoided.ValueRO.Blocks * retaliation.ValueRO.ResourcePerBlock });
    }
}

/// <summary>
/// Soul Harvest: each enemy that died this frame within Radius of the wearer heals it HealthShare of its max health and
/// gives ResourceShare of its max resource. Like Bloodrush, after all of this frame's damage and before CheckDeathSystem
/// removes the dead, so each death counts once.
/// </summary>
[UpdateInGroup(typeof(DamageSystemGroup), OrderLast = true)]
[UpdateBefore(typeof(CheckDeathSystem))]
[BurstCompile]
public partial struct SoulHarvestSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<SoulHarvest>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var deaths = new NativeList<float3>(Allocator.Temp);
        foreach (var (health, transform) in SystemAPI.Query<RefRO<Health>, RefRO<LocalTransform>>().WithAll<Enemy>().WithNone<DestroyWithChildren>())
            if (health.ValueRO.CurrentValue <= 0f) deaths.Add(transform.ValueRO.Position);
        if (deaths.IsEmpty) return;

        foreach (var (harvest, transform, health, healing, entity) in
                 SystemAPI.Query<RefRO<SoulHarvest>, RefRO<LocalTransform>, RefRO<Health>, DynamicBuffer<HealingInstance>>().WithEntityAccess())
        {
            if (health.ValueRO.CurrentValue <= 0f) continue;
            float radiusSq = harvest.ValueRO.Radius * harvest.ValueRO.Radius;
            int near = 0;
            foreach (var position in deaths)
                if (math.distancesq(position.xz, transform.ValueRO.Position.xz) <= radiusSq) near++;
            if (near == 0) continue;

            healing.Add(new HealingInstance { Value = near * harvest.ValueRO.HealthShare * health.ValueRO.MaxValue, Source = entity, Label = DamageLabel.SoulHarvest });
            if (SystemAPI.HasComponent<Resource>(entity) && SystemAPI.HasBuffer<ResourceChanger>(entity))
                SystemAPI.GetBuffer<ResourceChanger>(entity).Add(new ResourceChanger { Value = near * harvest.ValueRO.ResourceShare * SystemAPI.GetComponent<Resource>(entity).MaxValue });
        }
    }
}
