using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>Takes burning, poison and bleeding off you and every ally close by.</summary>
    [CreateAssetMenu(fileName = "Purify", menuName = "Active Skills/Purify")]
    public class PurifySkill : ActiveSkill<Purify>
    {
        [SerializeField] float cooldown = 20f;
        [Tooltip("Meters around you that allies are purified in, scaled by the area of effect stat")]
        public float Radius = 8f;

        public override SkillType Type => SkillType.Purify;
        public override float Cooldown => cooldown;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            description.Effects.Add(new SkillLine().Text("Removes Burning, Poison and Bleeding from you and allies nearby"));
            description.Effects.Add(AreaLine("Radius", Radius, stats));
        }

        protected override Purify Configure(Purify component, bool isNew)
        {
            component.Cooldown = cooldown;
            component.Radius = Radius;
            if (isNew) component.Elapsed = cooldown;  // Ready as soon as it's equipped
            return component;
        }
    }
}
