using Unity.Entities;
using UnityEngine;

namespace Equipment
{
    /// <summary>The wearer walks on water: turns on its WaterWalking (UnitMoverSystem and the movement skills treat water as floor).</summary>
    [CreateAssetMenu(fileName = "SurfaceTension", menuName = "Items/Legendary Powers/Surface Tension")]
    public class SurfaceTensionPower : LegendaryPower
    {
        public override void Apply(EntityManager entityManager, Entity entity)
        {
            if (entityManager.HasComponent<WaterWalking>(entity)) entityManager.SetComponentEnabled<WaterWalking>(entity, true);
        }

        public override void Remove(EntityManager entityManager, Entity entity)
        {
            if (entityManager.HasComponent<WaterWalking>(entity)) entityManager.SetComponentEnabled<WaterWalking>(entity, false);
        }
    }
}
