using Unity.Burst;
using Unity.Entities;
using UnityEngine;
using Unity.Collections;
using Unity.Transforms;
using Unity.Mathematics;

// Same as HealthUISystem: after everything that rotates units, before the transforms are calculated. Players' are
// hidden, as UnitBarHUD draws theirs.
[UpdateInGroup(typeof(FeedbackSystemGroup))]
public partial class ResourceUISystem : SystemBase
{
    protected override void OnUpdate()
    {
        Vector3 cameraForward = Vector3.zero;
        if(Camera.main != null)
        {
            cameraForward = Camera.main.transform.forward;
        }

        var bars = SystemAPI.GetComponentLookup<UnitBarParams>();
        var players = SystemAPI.GetComponentLookup<NetPlayer>(true);  // Every player, also the other machines' ones (Player is only on this machine's)
        var netBars = SystemAPI.GetComponentLookup<NetUnitBars>(true);
        foreach (var (resourceBar, resource, localTransform, entity) in SystemAPI.Query<RefRO<ResourceBarUI>, RefRO<Resource>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            float kind = players.HasComponent(entity) ? UnitBarKind.Hidden : UnitBarKind.Resource;
            // z: the ResourceType, which colours it (NetUnitBars, so every machine has it)
            float type = netBars.HasComponent(entity) ? (float)netBars[entity].ResourceType : 0f;
            if (bars.HasComponent(resourceBar.ValueRO.BarEntity))
                bars[resourceBar.ValueRO.BarEntity] = new UnitBarParams { Value = new float4(resource.ValueRO.CurrentValue / resource.ValueRO.MaxValue, kind, type, 0f) };

            var stickTransform = SystemAPI.GetComponentRW<LocalTransform>(resourceBar.ValueRO.StickEntity);
            stickTransform.ValueRW.Rotation = localTransform.ValueRO.InverseTransformRotation(quaternion.LookRotation(cameraForward, math.up()));
        }
    }
}


// Applies this frame's resource changes (costs, regeneration, gains), so it runs last
[BurstCompile]
[UpdateInGroup(typeof(HealthAndResourceSystemGroup), OrderLast = true)]
public partial struct UpdateResourcesSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (resource, entity) in SystemAPI.Query<RefRW<Resource>>().WithEntityAccess())
        {
            var instances = SystemAPI.GetBuffer<ResourceChanger>(entity);
            foreach(var instance in instances)
            {
                resource.ValueRW.CurrentValue += instance.Value;
            }
            resource.ValueRW.CurrentValue = Mathf.Clamp(resource.ValueRO.CurrentValue, 0.0f, resource.ValueRO.MaxValue);
            instances.Clear();
        }
    }
}

[UpdateInGroup(typeof(HealthAndResourceSystemGroup))]
partial struct ResourceRegenerationSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (resource, resourceChanger) in SystemAPI.Query<RefRO<Resource>, DynamicBuffer<ResourceChanger>>())
        {
            resourceChanger.Add(new ResourceChanger{Value = resource.ValueRO.Regeneration * SystemAPI.Time.DeltaTime});
        }
    }
}