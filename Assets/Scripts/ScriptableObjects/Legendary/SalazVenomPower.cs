using UnityEngine;

namespace Equipment
{
    /// <summary>Physical hits also deal a small poison hit, and the wearer is always poisoned.</summary>
    [CreateAssetMenu(fileName = "SalazVenom", menuName = "Items/Legendary Powers/Salaz Venom")]
    public class SalazVenomPower : LegendaryPower<SalazVenom>
    {
        [Tooltip("Poison damage of the extra hit on every Physical hit, before the wearer's Poison damage %")]
        public float PoisonDamage = 2f;

        protected override SalazVenom Configure(SalazVenom component, bool isNew)
        {
            component.PoisonDamage = PoisonDamage;
            return component;
        }
    }
}
