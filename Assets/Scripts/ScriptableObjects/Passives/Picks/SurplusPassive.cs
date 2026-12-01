using UnityEngine;

namespace Passives
{
    /// <summary>Generator skills give more resource.</summary>
    [CreateAssetMenu(fileName = "Surplus", menuName = "Passives/Surplus")]
    public class SurplusPassive : PassiveSkill<Surplus>
    {
        [Tooltip("Resource gained on every use of a skill tagged Generator")]
        public float ResourcePerUse = 2f;

        public override PassiveType Type => PassiveType.Surplus;

        protected override Surplus CreateComponent() => new Surplus { ResourcePerUse = ResourcePerUse };
    }
}
