using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>A fast thrust toward the cursor that stops at the first enemy in the way, hits it and leaves it Exposed.</summary>
    [CreateAssetMenu(fileName = "Lunge", menuName = "Active Skills/Lunge")]
    public class LungeSkill : ActiveSkill<Lunge>
    {
        [SerializeField] float cooldown = 18f;
        [Tooltip("Furthest it goes, in meters")]
        public float Range = 6f;
        [Tooltip("Meters per second")]
        public float Speed = 30f;
        [Tooltip("The hit: weapon damage * this")]
        public float WeaponDamageMultiplier = 1.2f;

        [Header("Exposed (on the enemy it hits)")]
        [Tooltip("Added to the critical chance of every hit against it: 0.2 = +20%")]
        public float CriticalChanceBonus = 0.2f;
        [Tooltip("Seconds")]
        public float ExposedDuration = 3f;

        public override SkillType Type => SkillType.Lunge;
        public override float Cooldown => cooldown;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            description.Damage.Add(WeaponDamageLine(DamageType.Physical, "Damage", 0f, 0f, WeaponDamageMultiplier, stats));
            description.Effects.Add(new SkillLine().Icon(GameIcons.Affix(Affix.CriticalChance))
                .Text($"Exposed: +{Pct(CriticalChanceBonus)} critical chance against it for {Num(ExposedDuration)} s"));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Distance), "Range", Range, null, " m"));
        }

        protected override Lunge Configure(Lunge component, bool isNew)
        {
            component.Cooldown = cooldown;
            component.Range = Range;
            component.Speed = Speed;
            component.WeaponDamageMultiplier = WeaponDamageMultiplier;
            component.CriticalChanceBonus = CriticalChanceBonus;
            component.ExposedDuration = ExposedDuration;
            if (isNew) component.Elapsed = cooldown;  // Ready as soon as it's equipped
            return component;
        }
    }
}
