using UnityEngine;

namespace Passives
{
    /// <summary>Skills tagged Invulnerable can be used while frozen.</summary>
    [CreateAssetMenu(fileName = "FrostBreaker", menuName = "Passives/FrostBreaker")]
    public class FrostBreakerPassive : PassiveSkill<FrostBreaker>
    {
        public override PassiveType Type => PassiveType.FrostBreaker;

        protected override FrostBreaker CreateComponent() => new FrostBreaker();
    }
}
