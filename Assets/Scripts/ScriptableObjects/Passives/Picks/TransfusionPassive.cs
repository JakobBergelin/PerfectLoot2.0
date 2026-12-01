using UnityEngine;

namespace Passives
{
    /// <summary>Resource spent on skills heals you.</summary>
    [CreateAssetMenu(fileName = "Transfusion", menuName = "Passives/Transfusion")]
    public class TransfusionPassive : PassiveSkill<Transfusion>
    {
        [Tooltip("Health healed per resource spent on skills, 0.2 = 20% of what you spend")]
        [Min(0f)] public float HealPerResource = 0.2f;

        public override PassiveType Type => PassiveType.Transfusion;

        protected override Transfusion CreateComponent() => new Transfusion { HealPerResource = HealPerResource };
    }
}
