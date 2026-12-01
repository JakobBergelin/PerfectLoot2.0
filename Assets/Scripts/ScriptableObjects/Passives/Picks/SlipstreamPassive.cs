using UnityEngine;

namespace Passives
{
    /// <summary>Mobility skills give resource.</summary>
    [CreateAssetMenu(fileName = "Slipstream", menuName = "Passives/Slipstream")]
    public class SlipstreamPassive : PassiveSkill<Slipstream>
    {
        [Tooltip("Resource gained on every use of a skill tagged Mobility")]
        public float ResourcePerUse = 5f;

        public override PassiveType Type => PassiveType.Slipstream;

        protected override Slipstream CreateComponent() => new Slipstream { ResourcePerUse = ResourcePerUse };
    }
}
