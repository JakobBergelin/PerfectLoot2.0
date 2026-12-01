using UnityEngine;

namespace Passives
{
    /// <summary>Flat cooldown reduction.</summary>
    [CreateAssetMenu(fileName = "Alacrity", menuName = "Passives/Alacrity")]
    public class AlacrityPassive : PassiveSkill<Alacrity>
    {
        [Tooltip("Cooldown reduction, 0.1 = 10%; stacks with other reductions like the affix")]
        [Range(0f, 1f)] public float CooldownReduction = 0.1f;

        public override PassiveType Type => PassiveType.Alacrity;

        protected override Alacrity CreateComponent() => new Alacrity { CooldownReduction = CooldownReduction };
    }
}
