using Unity.Entities;
using UnityEngine;

namespace Passives
{
    /// <summary>A selectable passive skill. One asset per PassiveType, equipped through PassiveSkillManager.</summary>
    public abstract class PassiveSkill : ScriptableObject
    {
        public string Name;
        public Sprite Icon;
        [TextArea] public string Description;
        [Tooltip("Players can equip it. Off: only for companions and enemies that list it.")]
        public bool PlayerSelectable = true;
        [Tooltip("Only characters of this class can pick it. None: every class.")]
        public ClassType Class;
        [Tooltip("Only characters with this resource can pick it. None: every resource.")]
        public ResourceType Resource;

        public abstract PassiveType Type { get; }

        /// <summary>Whether a player character of this class and resource can pick it.</summary>
        public bool PickableBy(ClassType characterClass, ResourceType resource) =>
            PlayerSelectable && (Class == ClassType.None || Class == characterClass) && (Resource == ResourceType.None || Resource == resource);

        /// <summary>Adds this passive's component to the entity (a player, companion or enemy), or refreshes its values if already present.</summary>
        public abstract void Apply(EntityManager entityManager, Entity entity);

        public abstract void Remove(EntityManager entityManager, Entity entity);
    }

    /// <summary>A passive backed by a single ECS component built from the asset's values.</summary>
    public abstract class PassiveSkill<T> : PassiveSkill where T : unmanaged, IComponentData
    {
        protected abstract T CreateComponent();

        public override void Apply(EntityManager entityManager, Entity entity)
        {
            if (!entityManager.HasComponent<T>(entity))
                entityManager.AddComponentData(entity, CreateComponent());
            else if (!ComponentType.ReadWrite<T>().IsZeroSized)
                entityManager.SetComponentData(entity, CreateComponent());
        }

        public override void Remove(EntityManager entityManager, Entity entity)
        {
            if (entityManager.HasComponent<T>(entity))
                entityManager.RemoveComponent<T>(entity);
        }
    }
}
