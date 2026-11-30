using Unity.Entities;
using UnityEngine;

/// <summary>
/// A permanent damaging patch for test levels (TestRangeBuilder's lava and fire floor): a Hazard that never runs out,
/// its own Source. HitsPlayers hurts players and companions, otherwise enemies.
/// </summary>
public class TestHazardAuthoring : MonoBehaviour
{
    public DamageType Type = DamageType.Fire;
    public float DamagePerSecond = 10f;
    public float Radius = 1.5f;
    public bool HitsPlayers;

    public class Baker : Baker<TestHazardAuthoring>
    {
        public override void Bake(TestHazardAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new Hazard
            {
                Type = authoring.Type,
                DamagePerSecond = authoring.DamagePerSecond,
                Radius = authoring.Radius,
                TimeRemaining = float.MaxValue,
                Origin = DamageLabel.Other,
                HitsPlayers = authoring.HitsPlayers,
            });
            AddComponent(entity, new Source { Entity = entity });
        }
    }
}
