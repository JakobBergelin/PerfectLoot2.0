using UnityEngine;

namespace Passives
{
    /// <summary>Flat movement speed.</summary>
    [CreateAssetMenu(fileName = "FleetFoot", menuName = "Passives/FleetFoot")]
    public class FleetFootPassive : PassiveSkill<FleetFoot>
    {
        [Tooltip("Movement speed, 0.1 = +10%")]
        public float MovementSpeed = 0.1f;

        public override PassiveType Type => PassiveType.FleetFoot;

        protected override FleetFoot CreateComponent() => new FleetFoot { MovementSpeed = MovementSpeed };
    }
}
