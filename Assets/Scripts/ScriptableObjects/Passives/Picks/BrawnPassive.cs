using UnityEngine;

namespace Passives
{
    /// <summary>Strength raises max health.</summary>
    [CreateAssetMenu(fileName = "Brawn", menuName = "Passives/Brawn")]
    public class BrawnPassive : PassiveSkill<Brawn>
    {
        [Tooltip("Max health per point of Strength")]
        public float HealthPerStrength = 0.5f;

        public override PassiveType Type => PassiveType.Brawn;

        protected override Brawn CreateComponent() => new Brawn { HealthPerStrength = HealthPerStrength };
    }
}
