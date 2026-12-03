using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>Sends out a lightning ball that flies between random enemies near you, striking each one it reaches.</summary>
    [CreateAssetMenu(fileName = "LightningFamiliar", menuName = "Active Skills/Lightning Familiar")]
    public class LightningFamiliarSkill : ActiveSkill<LightningFamiliar>
    {
        [SerializeField] float cooldown = 30f;
        [SerializeField] float resourceCost = 20f;
        [Tooltip("Seconds the ball flies")]
        public float Duration = 10f;
        [Tooltip("Lightning damage each time it strikes an enemy")]
        public float Damage = 5f;
        [Tooltip("Meters per second")]
        public float Speed = 9f;
        [Tooltip("Degrees per second it can turn: lower makes wider loops")]
        public float TurnRate = 270f;
        [Tooltip("Meters around you it picks enemies in")]
        public float SeekRadius = 10f;

        public override SkillType Type => SkillType.LightningFamiliar;
        public override float Cooldown => cooldown;
        public override float ResourceCost => resourceCost;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            description.Damage.Add(DamageLine(DamageType.Lightning, "Damage per strike", stats).Text(Num(Damage)));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Duration), "Flies for", Duration, null, " s"));
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Distance), "Seeks enemies within", SeekRadius, null, " m"));
        }

        protected override LightningFamiliar Configure(LightningFamiliar component, bool isNew)
        {
            component.Cooldown = cooldown;
            component.ResourceCost = resourceCost;
            component.Duration = Duration;
            component.Damage = Damage;
            component.Speed = Speed;
            component.TurnRate = TurnRate;
            component.SeekRadius = SeekRadius;
            if (isNew) component.Elapsed = cooldown;  // Ready as soon as it's equipped
            return component;
        }
    }
}
