using UnityEngine;

namespace Passives
{
    /// <summary>Projectiles bounce more.</summary>
    [CreateAssetMenu(fileName = "Ricochet", menuName = "Passives/Ricochet")]
    public class RicochetPassive : PassiveSkill<Ricochet>
    {
        [Tooltip("Extra bounces for your projectiles")]
        public int Bounces = 1;

        public override PassiveType Type => PassiveType.Ricochet;

        protected override Ricochet CreateComponent() => new Ricochet { Bounces = Bounces };
    }
}
