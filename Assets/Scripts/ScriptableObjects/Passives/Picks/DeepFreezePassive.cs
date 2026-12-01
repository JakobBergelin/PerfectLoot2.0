using UnityEngine;

namespace Passives
{
    /// <summary>Enemies frozen by your chill stay frozen longer.</summary>
    [CreateAssetMenu(fileName = "DeepFreeze", menuName = "Passives/DeepFreeze")]
    public class DeepFreezePassive : PassiveSkill<DeepFreeze>
    {
        [Tooltip("Seconds added to the freeze of an enemy your chill froze")]
        [Min(0f)] public float ExtraSeconds = 1f;

        public override PassiveType Type => PassiveType.DeepFreeze;

        protected override DeepFreeze CreateComponent() => new DeepFreeze { ExtraSeconds = ExtraSeconds };
    }
}
