using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>
    /// Conjures a sword of light for a while. Its weapon damage, which grows with Intelligence, replaces your weapon's,
    /// and your Melee Physical skills deal Lightning damage instead. With enough cooldown reduction it can always be up.
    /// </summary>
    [CreateAssetMenu(fileName = "Lightbringer", menuName = "Active Skills/Lightbringer")]
    public class LightbringerSkill : ActiveSkill<Lightbringer>
    {
        [Tooltip("Seconds before it can be used again, before cooldown reduction")]
        public float CooldownSeconds = 60f;
        [Tooltip("Seconds the sword lasts, scaled by the buff duration stat")]
        public float Duration = 40f;

        [Header("The sword's weapon damage, instead of your weapon's")]
        public float WeaponDamage = 2f;
        public float WeaponDamagePerIntelligence = 0.1f;
        [Tooltip("Share each hit's weapon damage varies by: 0.25 = ±25%")]
        [Range(0f, 1f)] public float WeaponDamageRange = 0.25f;

        public override SkillType Type => SkillType.Lightbringer;
        public override float Cooldown => CooldownSeconds;

        /// <summary>The sword's weapon damage for a caster with this much Intelligence (LightbringerStatsSystem).</summary>
        public static float SwordDamage(float weaponDamage, float perIntelligence, float intelligence) => Mathf.Max(0f, weaponDamage + perIntelligence * intelligence);

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            var line = new SkillLine().Icon(GameIcons.Affix(Affix.WeaponDamage)).Text("Sword's weapon damage: ");
            if (stats is StatBlock s)
            {
                float damage = SwordDamage(WeaponDamage, WeaponDamagePerIntelligence, s.Intelligence);
                line.Text(RangeText(damage * (1f - WeaponDamageRange), damage * (1f + WeaponDamageRange)) + " ");
            }
            line.Muted($"({Num(WeaponDamage)} + {Num(WeaponDamagePerIntelligence)} per").Icon(GameIcons.Affix(Affix.Intelligence)).Muted(")");
            description.Effects.Add(line);
            description.Effects.Add(new SkillLine().Icon(GameIcons.DamageType(DamageType.Lightning)).Text("Melee Physical skills deal Lightning damage"));
            float? duration = stats is StatBlock b ? Mathf.Max(0f, EffectApply.BuffDuration(Duration, b)) : (float?)null;
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Duration), "Lasts", Duration, duration, " s"));
        }

        protected override Lightbringer Configure(Lightbringer component, bool isNew)
        {
            component.Cooldown = CooldownSeconds;
            component.Duration = Duration;
            component.WeaponDamage = WeaponDamage;
            component.WeaponDamagePerIntelligence = WeaponDamagePerIntelligence;
            component.WeaponDamageRange = WeaponDamageRange;
            if (isNew) component.Elapsed = CooldownSeconds;
            return component;
        }
    }
}
