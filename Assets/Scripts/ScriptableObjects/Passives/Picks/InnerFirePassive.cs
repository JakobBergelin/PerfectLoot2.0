using UnityEngine;

namespace Passives
{
    /// <summary>Breaks free of a freeze at once, then has to wait.</summary>
    [CreateAssetMenu(fileName = "InnerFire", menuName = "Passives/InnerFire")]
    public class InnerFirePassive : PassiveSkill<InnerFire>
    {
        [Tooltip("Seconds after a thaw before the next freeze can be broken")]
        [Min(0f)] public float Cooldown = 20f;

        public override PassiveType Type => PassiveType.InnerFire;

        protected override InnerFire CreateComponent() => new InnerFire { Cooldown = Cooldown };
    }
}
