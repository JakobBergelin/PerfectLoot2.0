using UnityEngine;

namespace Passives
{
    /// <summary>More health and life on hit, but a steady health loss.</summary>
    [CreateAssetMenu(fileName = "Bloodletting", menuName = "Passives/Bloodletting")]
    public class BloodlettingPassive : PassiveSkill<Bloodletting>
    {
        [Tooltip("Health lost per second; it never takes you below 1 health")]
        [Min(0f)] public float HealthLossPerSecond = 2f;
        [Tooltip("Max health")]
        public float Health = 10f;
        [Tooltip("Life on Hit")]
        public float LifeOnHit = 3f;

        public override PassiveType Type => PassiveType.Bloodletting;

        protected override Bloodletting CreateComponent() => new Bloodletting { HealthLossPerSecond = HealthLossPerSecond, Health = Health, LifeOnHit = LifeOnHit };
    }
}
