using UnityEngine;

namespace Equipment
{
    /// <summary>Skills with a long cooldown (after cooldown reduction) get a second charge with its own cooldown.</summary>
    [CreateAssetMenu(fileName = "ExtraCharge", menuName = "Items/Legendary Powers/Extra Charge")]
    public class ExtraChargePower : LegendaryPower<ExtraCharge>
    {
        [Tooltip("Seconds: skills whose cooldown, after cooldown reduction, is above this get a spare charge")]
        public float CooldownThreshold = 50f;

        protected override ExtraCharge Configure(ExtraCharge component, bool isNew)
        {
            component.CooldownThreshold = CooldownThreshold;
            return component;
        }
    }
}
