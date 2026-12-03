using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Band of Echoes: every skill whose cooldown (after cooldown reduction, as the skill reports it) is above the power's
/// CooldownThreshold gets a spare charge with its own cooldown, so it can be cast twice. The skill's own timer is one
/// charge and Skill.SpareChargeRemaining the other: whenever the spare is closer to ready, the two swap (the skill's
/// timer is moved with Skill.CooldownReduction, which every cooldown skill applies next frame). A cast restarts the
/// skill's timer, so a ready spare takes its place once the key is let go and starts recharging. A spare that is gained (the item put
/// on, the cooldown grown past the threshold) starts recharging rather than ready. Runs after every skill has reported
/// this frame's cooldown.
/// </summary>
[UpdateInGroup(typeof(SkillSystemGroup), OrderLast = true)]
[BurstCompile]
public partial struct SkillChargeSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var charges = SystemAPI.GetComponentLookup<ExtraCharge>(true);

        foreach (var (skills, entity) in SystemAPI.Query<DynamicBuffer<Skill>>().WithEntityAccess())
        {
            bool hasPower = charges.HasComponent(entity);
            float threshold = hasPower ? charges[entity].CooldownThreshold : 0f;
            for (int i = 0; i < skills.Length; i++)
            {
                ref var skill = ref skills.ElementAt(i);
                float cooldown = skill.State.CooldownDuration;
                if (!hasPower || cooldown <= threshold)
                {
                    skill.HasSpareCharge = false;
                    skill.SpareChargeRemaining = 0f;
                    skill.State.MaxCharges = skill.State.ChargesReady = 0;
                    continue;
                }

                if (!skill.HasSpareCharge)
                {
                    skill.HasSpareCharge = true;
                    skill.SpareChargeRemaining = cooldown;
                }
                else skill.SpareChargeRemaining = math.max(0f, skill.SpareChargeRemaining - deltaTime);

                // The skill runs on whichever charge is closer to ready. Not while its key is held: skills cast while held,
                // so the spare would be cast right after the first. Each charge takes its own press.
                float remaining = math.max(0f, skill.State.CooldownRemaining - skill.CooldownReduction);
                if (!skill.State.IsPressed && skill.SpareChargeRemaining < remaining)
                {
                    skill.CooldownReduction += remaining - skill.SpareChargeRemaining;
                    (remaining, skill.SpareChargeRemaining) = (skill.SpareChargeRemaining, remaining);
                }

                skill.State.MaxCharges = 2;
                skill.State.ChargesReady = (remaining <= 0f ? 1 : 0) + (skill.SpareChargeRemaining <= 0f ? 1 : 0);
            }
        }
    }
}
