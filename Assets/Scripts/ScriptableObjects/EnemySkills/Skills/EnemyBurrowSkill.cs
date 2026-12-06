using UnityEngine;

namespace EnemySkills
{
    /// <summary>
    /// Dives into the ground as the cast begins, tunnels under the floor to the spot its target stood on and bursts out
    /// there as the marker fills. Give it a Circle telegraph: its Size is the hit's radius. Underground it takes no damage
    /// and units pass through it. The Cooldown counts from the dive, so it lingers above ground for Cooldown minus the
    /// telegraph's Duration before it dives again.
    /// </summary>
    [CreateAssetMenu(fileName = "Burrow", menuName = "Enemy Skills/Burrow")]
    public class EnemyBurrowSkill : EnemySkill<EnemyBurrow>
    {
        [Header("Emerging (its radius is the telegraph's Size)")]
        public float Damage = 4f;
        public DamageType DamageType = DamageType.Physical;
        [Tooltip("Push on hit, away from where it comes up")]
        public float HitForce = 2f;

        [Header("Dive")]
        [Tooltip("Seconds it takes to sink out of sight at the start of the telegraph")]
        public float DiveTime = 0.35f;
        [Tooltip("Meters under the floor while it tunnels")]
        public float Depth = 3f;

        public override EnemySkillType Type => EnemySkillType.Burrow;

        protected override EnemyBurrow Configure() => new EnemyBurrow
        {
            Damage = Damage,
            Type = DamageType,
            Radius = Telegraph.Size,
            HitForce = HitForce,
            DiveTime = Mathf.Min(DiveTime, Telegraph.Duration),
            Depth = Depth,
        };
    }
}
