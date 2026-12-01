using UnityEngine;

namespace Passives
{
    /// <summary>Nearby enemy deaths restore health and resource.</summary>
    [CreateAssetMenu(fileName = "SoulHarvest", menuName = "Passives/SoulHarvest")]
    public class SoulHarvestPassive : PassiveSkill<SoulHarvest>
    {
        [Tooltip("Meters from you an enemy has to die within")]
        [Min(0f)] public float Radius = 10f;
        [Tooltip("Share of your max health per death, 0.01 = 1%")]
        public float HealthShare = 0.01f;
        [Tooltip("Share of your max resource per death, 0.01 = 1%")]
        public float ResourceShare = 0.01f;

        public override PassiveType Type => PassiveType.SoulHarvest;

        protected override SoulHarvest CreateComponent() => new SoulHarvest { Radius = Radius, HealthShare = HealthShare, ResourceShare = ResourceShare };
    }
}
