using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

/// <summary>
/// What the player wears, by visual key (the asset name of the item's visual base, see RollableItem.VisualKey).
/// Written by InventoryManager; EquipmentVisualSystem turns it into part entities on the socket bones. Sent to every
/// machine, where NetEquippedVisualsSystem notices a change.
/// </summary>
public struct EquippedVisual : IBufferElementData
{
    [Unity.NetCode.GhostField] public FixedString64Bytes Key;
}

/// <summary>Added with a new EquippedVisual list; EquipmentVisualSystem rebuilds the parts and removes it.</summary>
public struct EquipmentVisualsChanged : IComponentData { }

/// <summary>A bone parts can be attached to, by name (head, chest, hand_R, ...).</summary>
public struct EquipmentSocket : IBufferElementData
{
    public FixedString32Bytes Name;
    public Entity Bone;
}

/// <summary>The part entities currently attached, so they can be removed when the equipment changes.</summary>
public struct EquipmentPartInstance : IBufferElementData
{
    public Entity Value;
}

/// <summary>Registry singleton (EquipmentVisualsAuthoring): one baked part prefab per item visual and socket.</summary>
public struct EquipmentPartPrefab : IBufferElementData
{
    public FixedString64Bytes Key;
    public FixedString32Bytes Socket;
    public Entity Prefab;
}

/// <summary>
/// Rebuilds a unit's equipment parts when its EquippedVisual list changes (or its Lightbringer sword comes or goes,
/// FormVisualSystem): every registered part of every equipped visual is instantiated and parented to its socket bone (the parts are modelled around that bone's rest position, so
/// they sit at its origin and follow its animation). The parts are in the unit's LinkedEntityGroup too, so they go
/// with it when it's destroyed (dying, a player leaving). Before transforms are calculated, like the other visual
/// feedback.
/// </summary>
[UpdateInGroup(typeof(FeedbackSystemGroup))]
public partial class EquipmentVisualSystem : SystemBase
{
    /// <summary>The visual of Lightbringer's sword of light (an EquipmentVisual with this Key), shown in WeaponSocket instead of the weapon.</summary>
    public const string LightbringerKey = "Lightbringer";
    const string WeaponSocket = "hand_R";

    EntityQuery _changed;

    protected override void OnCreate()
    {
        _changed = SystemAPI.QueryBuilder().WithAll<EquipmentVisualsChanged, EquippedVisual, EquipmentSocket, EquipmentPartInstance>().Build();
        RequireForUpdate(_changed);
        RequireForUpdate<EquipmentPartPrefab>();
    }

    protected override void OnUpdate()
    {
        var registry = SystemAPI.GetSingletonBuffer<EquipmentPartPrefab>(true).ToNativeArray(Allocator.Temp);
        using var units = _changed.ToEntityArray(Allocator.Temp);
        foreach (var unit in units)
        {
            var old = EntityManager.GetBuffer<EquipmentPartInstance>(unit).ToNativeArray(Allocator.Temp);
            var oldEntities = new NativeList<Entity>(Allocator.Temp);
            foreach (var part in old)
                if (EntityManager.Exists(part.Value)) AddWithGroup(part.Value, oldEntities);
            RemoveFromGroup(unit, oldEntities);
            foreach (var part in old)
                if (EntityManager.Exists(part.Value)) EntityManager.DestroyEntity(part.Value);
            EntityManager.GetBuffer<EquipmentPartInstance>(unit).Clear();

            var keys = new NativeList<EquippedVisual>(Allocator.Temp);
            keys.AddRange(EntityManager.GetBuffer<EquippedVisual>(unit).AsNativeArray());
            // Lightbringer: the sword of light takes the place of what's in the weapon hand
            bool sword = EntityManager.HasComponent<NetPlayerActions>(unit) && EntityManager.GetComponentData<NetPlayerActions>(unit).HasForm(NetPlayerActions.FormLightbringer);
            if (sword) keys.Add(new EquippedVisual { Key = LightbringerKey });
            var sockets = EntityManager.GetBuffer<EquipmentSocket>(unit).ToNativeArray(Allocator.Temp);
            var created = new NativeList<Entity>(Allocator.Temp);
            foreach (var key in keys)
            {
                foreach (var entry in registry)
                {
                    if (entry.Key != key.Key) continue;
                    if (sword && entry.Socket == WeaponSocket && entry.Key != LightbringerKey) continue;
                    var bone = Entity.Null;
                    foreach (var socket in sockets)
                        if (socket.Name == entry.Socket) bone = socket.Bone;
                    if (bone == Entity.Null || !EntityManager.Exists(bone)) continue;

                    var part = EntityManager.Instantiate(entry.Prefab);
                    EntityManager.AddComponentData(part, new Parent { Value = bone });
                    EntityManager.SetComponentData(part, LocalTransform.Identity);
                    created.Add(part);
                }
            }
            var instances = EntityManager.GetBuffer<EquipmentPartInstance>(unit);
            foreach (var part in created) instances.Add(new EquipmentPartInstance { Value = part });
            AddToGroup(unit, created);
            EntityManager.RemoveComponent<EquipmentVisualsChanged>(unit);
        }
    }

    // A part and its own linked entities (its children)
    void AddWithGroup(Entity part, NativeList<Entity> into)
    {
        if (!EntityManager.HasBuffer<LinkedEntityGroup>(part))
        {
            into.Add(part);
            return;
        }
        foreach (var linked in EntityManager.GetBuffer<LinkedEntityGroup>(part, true)) into.Add(linked.Value);
    }

    void AddToGroup(Entity unit, NativeList<Entity> parts)
    {
        if (!EntityManager.HasBuffer<LinkedEntityGroup>(unit)) return;
        var entities = new NativeList<Entity>(Allocator.Temp);
        foreach (var part in parts) AddWithGroup(part, entities);
        var group = EntityManager.GetBuffer<LinkedEntityGroup>(unit);
        foreach (var entity in entities) group.Add(entity);
    }

    void RemoveFromGroup(Entity unit, NativeList<Entity> entities)
    {
        if (entities.Length == 0 || !EntityManager.HasBuffer<LinkedEntityGroup>(unit)) return;
        var group = EntityManager.GetBuffer<LinkedEntityGroup>(unit);
        for (int i = group.Length - 1; i >= 0; i--)
            if (entities.Contains(group[i].Value)) group.RemoveAt(i);
    }
}
