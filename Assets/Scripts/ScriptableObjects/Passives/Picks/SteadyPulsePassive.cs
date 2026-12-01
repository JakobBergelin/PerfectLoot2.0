using UnityEngine;

namespace Passives
{
    /// <summary>Health regeneration is fixed, and nothing else heals you.</summary>
    [CreateAssetMenu(fileName = "SteadyPulse", menuName = "Passives/SteadyPulse")]
    public class SteadyPulsePassive : PassiveSkill<SteadyPulse>
    {
        [Tooltip("Health regenerated per second, whatever else you have")]
        public float HealthRegeneration = 7f;

        public override PassiveType Type => PassiveType.SteadyPulse;

        protected override SteadyPulse CreateComponent() => new SteadyPulse { HealthRegeneration = HealthRegeneration };
    }
}
