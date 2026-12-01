using UnityEngine;

namespace Passives
{
    /// <summary>Longer buffs, dearer skills.</summary>
    [CreateAssetMenu(fileName = "LingeringGrace", menuName = "Passives/LingeringGrace")]
    public class LingeringGracePassive : PassiveSkill<LingeringGrace>
    {
        [Tooltip("Buff duration, 0.3 = +30%")]
        public float BuffDuration = 0.3f;
        [Tooltip("Skill costs, 0.2 = +20%")]
        [Min(0f)] public float CostIncrease = 0.2f;

        public override PassiveType Type => PassiveType.LingeringGrace;

        protected override LingeringGrace CreateComponent() => new LingeringGrace { BuffDuration = BuffDuration, CostIncrease = CostIncrease };
    }
}
