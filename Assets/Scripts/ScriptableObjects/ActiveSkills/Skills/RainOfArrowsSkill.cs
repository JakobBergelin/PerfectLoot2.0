using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>
    /// Shoots a volley up; after a delay its arrows rain down in a wave over a large square at the cursor, row by row
    /// away from you, each hitting a small area for weapon damage.
    /// </summary>
    [CreateAssetMenu(fileName = "RainOfArrows", menuName = "Active Skills/Rain of Arrows")]
    public class RainOfArrowsSkill : ActiveSkill<RainOfArrows>
    {
        [SerializeField] float cooldown = 40f;
        [SerializeField] float resourceCost = 40f;
        [Tooltip("Meters from you the field's centre can be; a cursor further away puts it at this distance")]
        public float Range = 20f;
        [Tooltip("Seconds from the shot to the first row landing")]
        [Min(0f)] public float Delay = 2f;
        [Tooltip("Seconds from the first row landing to the last: the wave")]
        [Min(0f)] public float SweepTime = 0.6f;

        [Header("Arrows")]
        [Min(1)] public int ArrowCount = 50;
        [Tooltip("Side of the square field in meters, scaled by the area of effect stat")]
        public float FieldSize = 30f;
        public float WeaponDamageMultiplier = 6f;
        [Tooltip("Each arrow's hit radius, scaled by the area of effect stat")]
        public float ArrowRadius = 3f;

        public override SkillType Type => SkillType.RainOfArrows;
        public override float Cooldown => cooldown;
        public override float ResourceCost => resourceCost;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            description.Damage.Add(WeaponDamageLine(DamageType.Physical, "Damage per arrow", 0f, 0f, WeaponDamageMultiplier, stats));
            description.Effects.Add(new SkillLine().Text($"{ArrowCount} arrows rain down in a wave over a square at the cursor"));
            float? side = stats is StatBlock s ? FieldSize * s.AreaMultiplier : (float?)null;
            description.Effects.Add(ValueLine(GameIcons.Affix(Affix.AreaOfEffect), "Square side", FieldSize, side, " m"));
            description.Effects.Add(AreaLine("Arrow hit radius", ArrowRadius, stats));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Duration), "Lands after", Delay, null, " s"));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Distance), "Range", Range, null, " m"));
        }

        protected override RainOfArrows Configure(RainOfArrows component, bool isNew)
        {
            component.Cooldown = cooldown;
            component.ResourceCost = resourceCost;
            component.Range = Range;
            component.Delay = Delay;
            component.SweepTime = SweepTime;
            component.ArrowCount = ArrowCount;
            component.FieldSize = FieldSize;
            component.WeaponDamageMultiplier = WeaponDamageMultiplier;
            component.ArrowRadius = ArrowRadius;
            if (isNew) component.Elapsed = cooldown;  // Ready as soon as it's equipped
            return component;
        }
    }
}
