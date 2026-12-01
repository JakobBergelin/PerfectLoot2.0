using UnityEngine;

namespace Passives
{
    /// <summary>Shorter debuffs on you, less armor.</summary>
    [CreateAssetMenu(fileName = "Steadfast", menuName = "Passives/Steadfast")]
    public class SteadfastPassive : PassiveSkill<Steadfast>
    {
        [Tooltip("Debuffs on you (chill, freeze, bleed, burn, poison) last this much shorter, 0.2 = 20%")]
        [Range(0f, 0.9f)] public float DebuffReduction = 0.2f;
        [Tooltip("Armor lost")]
        public int ArmorPenalty = 10;

        public override PassiveType Type => PassiveType.Steadfast;

        protected override Steadfast CreateComponent() => new Steadfast { DebuffReduction = DebuffReduction, ArmorPenalty = ArmorPenalty };
    }
}
