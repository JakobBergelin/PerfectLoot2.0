using Unity.Burst;
using Unity.Entities;
using Unity.NetCode;

/// <summary>
/// On unit ghosts with health (NetReplicatedAuthoring): what the bars over its head show besides health and resource,
/// which only the host's gameplay knows. Read by the bars on every machine (UnitBarHUD, HealthUISystem, ResourceUISystem).
/// </summary>
public struct NetUnitBars : IComponentData
{
    [GhostField(Quantization = 100)] public float Barrier;  // Barrier.Value
    [GhostField] public byte Refraction;                    // Refraction stacks left (0 while it's off)
    [GhostField] public ResourceType ResourceType;          // UnitResource.Type, which colours the resource bar
}

/// <summary>The host: fills each unit's NetUnitBars from its Barrier, Refraction and UnitResource.</summary>
[UpdateInGroup(typeof(HealthAndResourceSystemGroup), OrderLast = true)]
[WorldSystemFilter(GameWorlds.Server)]
[BurstCompile]
public partial struct NetUnitBarsWriteSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var barriers = SystemAPI.GetComponentLookup<Barrier>(true);
        var refractions = SystemAPI.GetComponentLookup<Refraction>(true);
        var resources = SystemAPI.GetComponentLookup<UnitResource>(true);
        foreach (var (bars, entity) in SystemAPI.Query<RefRW<NetUnitBars>>().WithEntityAccess())
        {
            var value = new NetUnitBars
            {
                Barrier = barriers.HasComponent(entity) ? barriers[entity].Value : 0f,
                Refraction = (byte)(refractions.HasComponent(entity) && refractions.IsComponentEnabled(entity) ? refractions[entity].Stacks : 0),
                ResourceType = resources.HasComponent(entity) ? resources[entity].Type : ResourceType.None,
            };
            // Only written when it changes, so an unchanged ghost isn't sent again
            if (value.Barrier != bars.ValueRO.Barrier || value.Refraction != bars.ValueRO.Refraction || value.ResourceType != bars.ValueRO.ResourceType)
                bars.ValueRW = value;
        }
    }
}
