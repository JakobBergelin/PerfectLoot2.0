using Unity.Entities;
using UnityEngine;

/// <summary>
/// Which effects a unit plays when hit and when it dies (VfxSystem), and what its body is made of (how its parts fall
/// when it breaks apart, DeathPieces.Feel). Units without one use UnitHit, UndeadDeath and Flesh.
/// </summary>
public struct UnitVfx : IComponentData
{
    public VfxType Hit;
    public VfxType Death;
    public DeathMaterial Material;
}

/// <summary>On a unit's visual prefab root: its hit and death effects, and what it's made of.</summary>
public class UnitVfxAuthoring : MonoBehaviour
{
    public VfxType Hit = VfxType.UnitHit;
    public VfxType Death = VfxType.UndeadDeath;
    public DeathMaterial Material = DeathMaterial.Flesh;

    public class Baker : Baker<UnitVfxAuthoring>
    {
        public override void Bake(UnitVfxAuthoring authoring)
        {
            AddComponent(GetEntity(TransformUsageFlags.Dynamic), new UnitVfx { Hit = authoring.Hit, Death = authoring.Death, Material = authoring.Material });
        }
    }
}
