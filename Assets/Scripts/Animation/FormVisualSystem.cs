using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

/// <summary>Registry singleton (FormModelsAuthoring): the model prefabs players turn into.</summary>
public struct FormModelPrefabs : IComponentData
{
    public Entity Bear;
}

/// <summary>On a form's model (a bear): the player it stands in for, whose state it animates (RigidAnimationSystem).</summary>
public struct FormOf : IComponentData
{
    public Entity Player;
}

/// <summary>On a player: the forms FormVisualSystem last showed, and the form model it spawned (Entity.Null for none).</summary>
public struct FormsShown : IComponentData
{
    public byte Forms;
    public Entity Model;
}

/// <summary>
/// Shows a player's forms (NetPlayerActions.Forms) on every machine. Bear: a bear model is parented to the player and
/// animates from its state, while HiddenModelSystem hides the player's own model. Lightbringer: EquipmentVisualSystem
/// rebuilds the equipment parts with the sword of light in hand. Structural changes, so on the main thread.
/// </summary>
[UpdateInGroup(typeof(FeedbackSystemGroup))]
[UpdateBefore(typeof(EquipmentVisualSystem))]
[UpdateBefore(typeof(HiddenModelSystem))]
public partial class FormVisualSystem : SystemBase
{
    protected override void OnCreate() => RequireForUpdate<NetPlayerActions>();

    protected override void OnUpdate()
    {
        var changed = new NativeList<Entity>(Allocator.Temp);
        foreach (var (actions, entity) in SystemAPI.Query<RefRO<NetPlayerActions>>().WithEntityAccess())
        {
            byte shown = SystemAPI.HasComponent<FormsShown>(entity) ? SystemAPI.GetComponent<FormsShown>(entity).Forms : (byte)0;
            if (actions.ValueRO.Forms != shown) changed.Add(entity);
        }
        if (changed.Length == 0) return;

        SystemAPI.TryGetSingleton<FormModelPrefabs>(out var prefabs);
        foreach (var player in changed)
        {
            byte forms = EntityManager.GetComponentData<NetPlayerActions>(player).Forms;
            var shown = EntityManager.HasComponent<FormsShown>(player) ? EntityManager.GetComponentData<FormsShown>(player) : default;

            bool bear = (forms & NetPlayerActions.FormBear) != 0;
            if (bear && shown.Model == Entity.Null && prefabs.Bear != Entity.Null) shown.Model = Spawn(player, prefabs.Bear);
            else if (!bear && shown.Model != Entity.Null)
            {
                Despawn(player, shown.Model);
                shown.Model = Entity.Null;
            }

            // The sword of light replaces what's in hand
            bool swordChanged = ((forms ^ shown.Forms) & NetPlayerActions.FormLightbringer) != 0;
            if (swordChanged && EntityManager.HasBuffer<EquippedVisual>(player) && !EntityManager.HasComponent<EquipmentVisualsChanged>(player))
                EntityManager.AddComponent<EquipmentVisualsChanged>(player);

            shown.Forms = forms;
            if (EntityManager.HasComponent<FormsShown>(player)) EntityManager.SetComponentData(player, shown);
            else EntityManager.AddComponentData(player, shown);
        }
    }

    // The model and its parts go in the player's LinkedEntityGroup, so they go with it (dying, a player leaving)
    Entity Spawn(Entity player, Entity prefab)
    {
        var model = EntityManager.Instantiate(prefab);
        EntityManager.AddComponentData(model, new Parent { Value = player });
        EntityManager.SetComponentData(model, LocalTransform.Identity);
        EntityManager.AddComponentData(model, new FormOf { Player = player });
        if (EntityManager.HasBuffer<LinkedEntityGroup>(player))
        {
            using var parts = Parts(model);
            var group = EntityManager.GetBuffer<LinkedEntityGroup>(player);
            foreach (var part in parts) group.Add(part);
        }
        return model;
    }

    void Despawn(Entity player, Entity model)
    {
        if (!EntityManager.Exists(model)) return;
        if (EntityManager.HasBuffer<LinkedEntityGroup>(player))
        {
            using var parts = Parts(model);
            var group = EntityManager.GetBuffer<LinkedEntityGroup>(player);
            for (int i = group.Length - 1; i >= 0; i--)
                if (parts.Contains(group[i].Value)) group.RemoveAt(i);
        }
        EntityManager.DestroyEntity(model);
    }

    NativeList<Entity> Parts(Entity model)
    {
        var parts = new NativeList<Entity>(Allocator.Temp);
        if (!EntityManager.HasBuffer<LinkedEntityGroup>(model)) parts.Add(model);
        else foreach (var linked in EntityManager.GetBuffer<LinkedEntityGroup>(model, true)) parts.Add(linked.Value);
        return parts;
    }
}
