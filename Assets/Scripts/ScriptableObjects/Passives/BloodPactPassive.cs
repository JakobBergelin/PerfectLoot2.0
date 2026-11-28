namespace Passives
{
    /// <summary>The wearer's companions' hits use its Life on Hit, Resource on Hit and Resource Steal.</summary>
    [UnityEngine.CreateAssetMenu(fileName = "BloodPact", menuName = "Passives/Blood Pact")]
    public class BloodPactPassive : PassiveSkill<BloodPact>
    {
        public override PassiveType Type => PassiveType.BloodPact;

        protected override BloodPact CreateComponent() => new BloodPact();
    }
}
