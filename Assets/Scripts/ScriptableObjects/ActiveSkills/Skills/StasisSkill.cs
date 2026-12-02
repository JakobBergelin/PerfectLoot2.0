using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>
    /// Holds the health of the ally nearest the cursor (you included) still for a while. Every change to it waits until
    /// the end, healing and regeneration counting double, and then lands all at once.
    /// </summary>
    [CreateAssetMenu(fileName = "Stasis", menuName = "Active Skills/Stasis")]
    public class StasisSkill : ActiveSkill<Stasis>
    {
        [SerializeField] float cooldown = 20f;
        [SerializeField] float resourceCost = 25f;
        [Tooltip("Seconds health is held, scaled by the buff duration stat")]
        public float Duration = 5f;
        [Tooltip("Healing and regeneration taken meanwhile count this many times")]
        public float GainMultiplier = 2f;
        [Tooltip("Meters from you an ally can be")]
        public float Range = 12f;

        public override SkillType Type => SkillType.Stasis;
        public override float Cooldown => cooldown;
        public override float ResourceCost => resourceCost;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            description.Effects.Add(new SkillLine().Text("Health of the ally nearest the cursor, or yours, doesn't change; all changes land when it ends"));
            description.Effects.Add(new SkillLine().Icon(GameIcons.Affix(Affix.HealthRegeneration)).Text($"Healing and regeneration meanwhile count ×{Num(GainMultiplier)}"));
            float? duration = stats is StatBlock s ? Mathf.Max(0f, EffectApply.BuffDuration(Duration, s)) : (float?)null;
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Duration), "Lasts", Duration, duration, " s"));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Distance), "Range", Range, null, " m"));
        }

        protected override Stasis Configure(Stasis component, bool isNew)
        {
            component.Cooldown = cooldown;
            component.ResourceCost = resourceCost;
            component.Duration = Duration;
            component.GainMultiplier = GainMultiplier;
            component.Range = Range;
            if (isNew) component.Elapsed = cooldown;  // Ready as soon as it's equipped
            return component;
        }
    }
}
