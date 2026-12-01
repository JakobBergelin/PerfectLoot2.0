using UnityEngine;

namespace Passives
{
    /// <summary>Blocking gives resource.</summary>
    [CreateAssetMenu(fileName = "Retaliation", menuName = "Passives/Retaliation")]
    public class RetaliationPassive : PassiveSkill<Retaliation>
    {
        [Tooltip("Resource gained for every hit you block")]
        public float ResourcePerBlock = 5f;

        public override PassiveType Type => PassiveType.Retaliation;

        protected override Retaliation CreateComponent() => new Retaliation { ResourcePerBlock = ResourcePerBlock };
    }
}
