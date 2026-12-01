using UnityEngine;

namespace Passives
{
    /// <summary>Melee attacks reach further.</summary>
    [CreateAssetMenu(fileName = "LongReach", menuName = "Passives/LongReach")]
    public class LongReachPassive : PassiveSkill<LongReach>
    {
        [Tooltip("Meters added to weapon reach (unarmed too)")]
        public float WeaponReach = 1.5f;

        public override PassiveType Type => PassiveType.LongReach;

        protected override LongReach CreateComponent() => new LongReach { WeaponReach = WeaponReach };
    }
}
