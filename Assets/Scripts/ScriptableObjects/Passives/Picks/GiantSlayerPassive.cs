using UnityEngine;

namespace Passives
{
    /// <summary>More damage to bosses.</summary>
    [CreateAssetMenu(fileName = "GiantSlayer", menuName = "Passives/GiantSlayer")]
    public class GiantSlayerPassive : PassiveSkill<GiantSlayer>
    {
        [Tooltip("Damage to dungeon bosses, 0.1 = +10%")]
        public float DamageBonus = 0.1f;

        public override PassiveType Type => PassiveType.GiantSlayer;

        protected override GiantSlayer CreateComponent() => new GiantSlayer { DamageBonus = DamageBonus };
    }
}
