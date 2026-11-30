using Unity.Entities;
using UnityEngine;

/// <summary>
/// On PlayerPrefabAuthoring (in every level's Entities subscene): bakes the models players turn into (Bear Form), so
/// FormVisualSystem can show them. TransformationModelBuilder fills it.
/// </summary>
public class FormModelsAuthoring : MonoBehaviour
{
    [Tooltip("A rigid model (RigidAnimationAuthoring, no collider): BearFormVisuals")]
    public GameObject Bear;

    public class Baker : Baker<FormModelsAuthoring>
    {
        public override void Bake(FormModelsAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.None);
            AddComponent(entity, new FormModelPrefabs
            {
                Bear = authoring.Bear != null ? GetEntity(authoring.Bear, TransformUsageFlags.Dynamic) : Entity.Null,
            });
        }
    }
}
