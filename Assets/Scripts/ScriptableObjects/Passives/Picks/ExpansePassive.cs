using UnityEngine;

namespace Passives
{
    /// <summary>Area of effect from Intelligence.</summary>
    [CreateAssetMenu(fileName = "Expanse", menuName = "Passives/Expanse")]
    public class ExpansePassive : PassiveSkill<Expanse>
    {
        [Tooltip("Area of effect per point of Intelligence, 0.005 = +0.5%")]
        public float AreaPerIntelligence = 0.005f;

        public override PassiveType Type => PassiveType.Expanse;

        protected override Expanse CreateComponent() => new Expanse { AreaPerIntelligence = AreaPerIntelligence };
    }
}
