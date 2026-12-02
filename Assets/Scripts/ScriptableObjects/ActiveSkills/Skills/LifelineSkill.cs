using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>
    /// Channeled: a beam of light heals the ally nearest the cursor (you included) while held, draining resource. Healing
    /// grows with Intelligence.
    /// </summary>
    [CreateAssetMenu(fileName = "Lifeline", menuName = "Active Skills/Lifeline")]
    public class LifelineSkill : ActiveSkill<Lifeline>
    {
        [Tooltip("Paid once when the channel starts")]
        [SerializeField] float resourceCost = 4f;
        [Tooltip("Drained while channeling")]
        [SerializeField] float resourceCostPerSecond = 10f;

        [Header("Healing")]
        public float HealPerSecond = 3f;
        public float HealPerSecondPerIntelligence = 0.2f;
        [Tooltip("Seconds between heals")]
        public float TickInterval = 0.25f;
        [Tooltip("Meters from you an ally can be")]
        public float Range = 12f;
        [Tooltip("Movement speed taken off while channeling (0.4 = 40%)")]
        public float Slow = 0.4f;

        public override SkillType Type => SkillType.Lifeline;
        public override float ResourceCost => resourceCost;
        public override float ResourceCostPerSecond => resourceCostPerSecond;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            var line = new SkillLine().Icon(GameIcons.Affix(Affix.Health)).Text("Heals per second: ");
            if (stats is StatBlock s) line.Text(Num(Mathf.Max(0f, HealPerSecond + HealPerSecondPerIntelligence * s.Intelligence)) + " ");
            line.Muted($"({Num(HealPerSecond)} + {Num(HealPerSecondPerIntelligence)} per").Icon(GameIcons.Affix(Affix.Intelligence)).Muted(")");
            description.Effects.Add(line);
            description.Effects.Add(new SkillLine().Text("Heals the ally nearest the cursor, or you"));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Distance), "Range", Range, null, " m"));
            description.Effects.Add(ValueLine(GameIcons.Affix(Affix.MovementSpeed), "Slowed while channeling", Slow * 100f, null, "%"));
        }

        protected override Lifeline Configure(Lifeline component, bool isNew)
        {
            component.ResourceCost = resourceCost;
            component.ResourceCostPerSecond = resourceCostPerSecond;
            component.HealPerSecond = HealPerSecond;
            component.HealPerSecondPerIntelligence = HealPerSecondPerIntelligence;
            component.TickInterval = TickInterval;
            component.Range = Range;
            component.Slow = Slow;
            return component;
        }
    }
}
