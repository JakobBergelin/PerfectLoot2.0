using UnityEngine;

namespace Passives
{
    /// <summary>More damage to enemies with low health.</summary>
    [CreateAssetMenu(fileName = "Executioner", menuName = "Passives/Executioner")]
    public class ExecutionerPassive : PassiveSkill<Executioner>
    {
        [Tooltip("Enemies below this share of their max health take the bonus, 0.3 = 30%")]
        [Range(0f, 1f)] public float HealthThreshold = 0.3f;
        [Tooltip("Damage to them, 0.2 = +20%")]
        public float DamageBonus = 0.2f;

        public override PassiveType Type => PassiveType.Executioner;

        protected override Executioner CreateComponent() => new Executioner { HealthThreshold = HealthThreshold, DamageBonus = DamageBonus };
    }
}
