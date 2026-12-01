using UnityEngine;

namespace Passives
{
    /// <summary>Faster while out of combat.</summary>
    [CreateAssetMenu(fileName = "Prowl", menuName = "Passives/Prowl")]
    public class ProwlPassive : PassiveSkill<Prowl>
    {
        [Tooltip("Movement speed while out of combat, 0.25 = +25%")]
        public float MovementSpeed = 0.25f;

        public override PassiveType Type => PassiveType.Prowl;

        protected override Prowl CreateComponent() => new Prowl { MovementSpeed = MovementSpeed };
    }
}
