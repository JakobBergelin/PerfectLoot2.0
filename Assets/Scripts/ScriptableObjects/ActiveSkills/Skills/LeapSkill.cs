using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>Jumps to the cursor in an arc, over walls, and hits every enemy around where it lands. Stronger with more Strength.</summary>
    [CreateAssetMenu(fileName = "Leap", menuName = "Active Skills/Leap")]
    public class LeapSkill : ActiveSkill<Leap>
    {
        [SerializeField] float cooldown = 8f;
        [Tooltip("Furthest it lands from the caster, in meters")]
        public float Range = 10f;
        [Tooltip("Seconds in the air")]
        public float AirTime = 0.5f;
        [Tooltip("Meters at the top of the arc")]
        public float Height = 2.5f;

        [Header("Landing hit")]
        [Tooltip("Weapon damage * this, before Strength")]
        public float WeaponDamageMultiplier = 1f;
        [Tooltip("The damage is multiplied by 1 + Strength * this")]
        public float DamagePerStrength = 0.05f;
        public float Radius = 3f;
        [Tooltip("How hard enemies are thrown outward")]
        public float HitForce = 8f;

        public override SkillType Type => SkillType.Leap;
        public override float Cooldown => cooldown;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            float multiplier = WeaponDamageMultiplier * (stats is StatBlock s ? 1f + s.Strength * DamagePerStrength : 1f);
            description.Damage.Add(WeaponDamageLine(DamageType.Physical, "Landing damage", 0f, 0f, multiplier, stats));
            description.Effects.Add(new SkillLine().Icon(GameIcons.Affix(Affix.Strength)).Text($"+{Num(DamagePerStrength * 100f)}% damage per Strength"));
            description.Effects.Add(AreaLine("Landing radius", Radius, stats));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Distance), "Range", Range, null, " m"));
        }

        protected override Leap Configure(Leap component, bool isNew)
        {
            component.Cooldown = cooldown;
            component.Range = Range;
            component.AirTime = AirTime;
            component.Height = Height;
            component.WeaponDamageMultiplier = WeaponDamageMultiplier;
            component.DamagePerStrength = DamagePerStrength;
            component.Radius = Radius;
            component.HitForce = HitForce;
            if (isNew) component.Elapsed = cooldown;  // Ready as soon as it's equipped
            return component;
        }
    }
}
