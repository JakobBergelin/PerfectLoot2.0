using UnityEngine;

namespace Passives
{
    /// <summary>More damage dealt, more damage taken.</summary>
    [CreateAssetMenu(fileName = "GlassCannon", menuName = "Passives/GlassCannon")]
    public class GlassCannonPassive : PassiveSkill<GlassCannon>
    {
        [Tooltip("Damage, 0.1 = +10%")]
        public float DamageBonus = 0.1f;
        [Tooltip("Damage taken, 0.1 = +10%")]
        public float DamageTaken = 0.1f;

        public override PassiveType Type => PassiveType.GlassCannon;

        protected override GlassCannon CreateComponent() => new GlassCannon { DamageBonus = DamageBonus, DamageTaken = DamageTaken };
    }
}
