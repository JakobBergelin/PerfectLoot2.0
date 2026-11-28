using LevelGeneration;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using Unity.Transforms;

/// <summary>
/// Charged (lightning hits): releases the charge as a lightning attack around the unit, hitting the others nearby but not
/// the unit itself or the attacker. Instant, so not an effect. A unit over water conducts it instead: every other unit
/// over the same body of water (WaterGrid) takes the charge, however far away, players included, the attacker too.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(DamageSystemGroup))]
[UpdateAfter(typeof(EffectSystemGroup))]
public partial class LightningSystem : SystemBase
{
    /// <summary>Seconds a body of water flashes after conducting a charge (only shown).</summary>
    public const float ShockFlash = 0.4f;

    private BeginInitializationEntityCommandBufferSystem _beginInitializationEntityCommandBufferSystem;

    [BurstCompile]
    protected override void OnCreate()
    {
        _beginInitializationEntityCommandBufferSystem = World.GetExistingSystemManaged<BeginInitializationEntityCommandBufferSystem>();
    }

    [BurstCompile]
    protected override void OnUpdate()
    {
        var commandBuffer = _beginInitializationEntityCommandBufferSystem.CreateCommandBuffer();
        bool hasWater = SystemAPI.TryGetSingletonEntity<WaterGrid>(out var gridEntity);
        var grid = hasWater ? SystemAPI.GetComponent<WaterGrid>(gridEntity) : default;
        var shocked = new NativeList<int>(Allocator.Temp);

        foreach (var (instances, localTransform, entity) in SystemAPI.Query<DynamicBuffer<ChargedInstance>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            int body = hasWater ? BodyAt(gridEntity, grid, localTransform.ValueRO.Position) : -1;
            for(int i = 0; i < instances.Length; i++)
            {
                if (body >= 0)
                {
                    Conduct(gridEntity, grid, body, entity, instances[i]);
                    if (!shocked.Contains(body)) shocked.Add(body);
                    continue;
                }

                var newEntity = commandBuffer.CreateEntity();

                commandBuffer.AddComponent(newEntity, new LocalTransform{Position = localTransform.ValueRO.Position, Rotation = Quaternion.identity, Scale = 1f});
                commandBuffer.AddComponent(newEntity, new Attack{Origin = DamageLabel.Charged, Damage = instances[i].Damage, Type = DamageType.Lightning, Radius = instances[i].Radius, DamageHierarchy = DamageHierarchy.Sub});
                commandBuffer.AddComponent(newEntity, new DestroyWithChildren{});
                commandBuffer.AddComponent(newEntity, new Source{Entity = instances[i].Source});
                // The charge jumps away from the charged unit
                commandBuffer.AddBuffer<IgnoreEntity>(newEntity).Add(new IgnoreEntity{Entity = entity, GraceTimer = 1f});
                if(SystemAPI.HasComponent<Enemy>(entity))
                {
                    commandBuffer.AddComponent(newEntity, new AttackTarget{TargetType = TargetType.Enemy});
                }

            }
            instances.Clear();
        }

        // The flash across each body that conducted, here and on the clients
        if (shocked.Length == 0) return;
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        for (int i = 0; i < cells.Length; i++)
            if (cells[i].IsWater && shocked.Contains(cells[i].Body)) cells.ElementAt(i).Shock = ShockFlash;
        foreach (int body in shocked) NetPortal.Send(EntityManager, new WaterShockRpc { Body = body });
    }

    // The body of water under a position, or -1 (dry, or outside the grid)
    int BodyAt(Entity gridEntity, in WaterGrid grid, Unity.Mathematics.float3 position)
    {
        int cell = grid.CellAt(position);
        return cell < 0 ? -1 : SystemAPI.GetBuffer<WaterCell>(gridEntity)[cell].Body;
    }

    // The charge as a sub hit on every living unit over the body, except the charged unit itself
    void Conduct(Entity gridEntity, in WaterGrid grid, int body, Entity charged, in ChargedInstance charge)
    {
        foreach (var (health, transform, damage, unit) in SystemAPI.Query<RefRO<Health>, RefRO<LocalTransform>, DynamicBuffer<DamageInstance>>()
                     .WithNone<RigidDeath>().WithEntityAccess())
        {
            if (unit == charged || health.ValueRO.CurrentValue <= 0f || BodyAt(gridEntity, grid, transform.ValueRO.Position) != body) continue;
            damage.Add(new DamageInstance
            {
                Damage = charge.Damage, Type = DamageType.Lightning, Hierarchy = DamageHierarchy.Sub, Source = charge.Source, Origin = DamageLabel.Charged,
            });
        }
    }
}
