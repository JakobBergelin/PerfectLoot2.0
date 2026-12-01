using UnityEngine;

namespace Passives
{
    /// <summary>Less damage from elemental hits.</summary>
    [CreateAssetMenu(fileName = "ElementalWard", menuName = "Passives/ElementalWard")]
    public class ElementalWardPassive : PassiveSkill<ElementalWard>
    {
        [Tooltip("Cold, fire, lightning and poison hits on you deal this much less, after resistances: 0.15 = -15%")]
        [Range(0f, 1f)] public float DamageReduction = 0.15f;

        public override PassiveType Type => PassiveType.ElementalWard;

        protected override ElementalWard CreateComponent() => new ElementalWard { DamageReduction = DamageReduction };
    }
}
