using Equipment;
using UnityEngine;

namespace ActiveSkills
{
    /// <summary>Turns you into a bear for a while: more health and armor, slower, your hits push harder and you can't be knocked back.</summary>
    [CreateAssetMenu(fileName = "BearForm", menuName = "Active Skills/Bear Form")]
    public class BearFormSkill : ActiveSkill<BearForm>
    {
        [Tooltip("Seconds before it can be used again, before cooldown reduction")]
        public float CooldownSeconds = 30f;
        [Tooltip("Seconds the form lasts, scaled by the buff duration stat")]
        public float Duration = 12f;
        [Tooltip("Max health added while a bear; current health rises with it")]
        public float Health = 100f;
        public int Armor = 25;
        [Tooltip("Added to the movement speed stat: -0.15 = 15% slower")]
        public float MovementSpeed = -0.15f;
        [Tooltip("Added to the knockback stat: 0.5 = your hits push 50% further")]
        public float Knockback = 0.5f;

        public override SkillType Type => SkillType.BearForm;
        public override float Cooldown => CooldownSeconds;

        public override void Describe(SkillDescription description, StatBlock? stats)
        {
            float? duration = stats is StatBlock s ? Mathf.Max(0f, EffectApply.BuffDuration(Duration, s)) : (float?)null;
            description.Effects.Add(ValueLine(GameIcons.Stat(StatIcon.Duration), "Lasts", Duration, duration, " s"));
            description.Effects.Add(new SkillLine().Icon(GameIcons.Affix(Affix.Health)).Text($"+{Num(Health)} health"));
            description.Effects.Add(new SkillLine().Icon(GameIcons.Affix(Affix.Armor)).Text($"+{Armor} armor"));
            description.Effects.Add(new SkillLine().Icon(GameIcons.Affix(Affix.MovementSpeed)).Text($"{Pct(-MovementSpeed)} slower"));
            description.Effects.Add(new SkillLine().Icon(GameIcons.Affix(Affix.Knockback)).Text($"+{Pct(Knockback)} knockback, and you can't be knocked back"));
        }

        protected override BearForm Configure(BearForm component, bool isNew)
        {
            component.Cooldown = CooldownSeconds;
            component.Duration = Duration;
            component.Health = Health;
            component.Armor = Armor;
            component.MovementSpeed = MovementSpeed;
            component.Knockback = Knockback;
            if (isNew) component.Elapsed = CooldownSeconds;
            return component;
        }
    }
}
