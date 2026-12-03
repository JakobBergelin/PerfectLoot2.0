using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Rendering;
using Unity.Transforms;

/// <summary>
/// Picks each rigid model's clip from gameplay state and poses its bones: Death while RigidDeath, Hit when a hit flash
/// starts, Attack when a melee attack fires (both play once), otherwise Move or Idle from how fast it moves.
/// A player's skills come from its NetPlayerActions, on every machine: a held state's loop first (Dash, Spin, Tuck while
/// rolling or flying, Guard, Channel while channeling or hooking), then the clip of a skill just used (SkillClips, once),
/// and Cast while Fireball is held once nothing else plays; a model without a skill's clip plays Attack. A form's model
/// (FormOf: Bear Form's bear) plays from its player's state. Clip changes cross-fade. Before transforms are calculated,
/// like the other visual feedback.
/// </summary>
[UpdateInGroup(typeof(FeedbackSystemGroup))]
[BurstCompile]
public partial struct RigidAnimationSystem : ISystem
{
    const float CrossFade = 0.12f;
    // Horizontal speed (m/s) above which Move starts, and below which it goes back to Idle
    const float MoveSpeed = 0.5f;
    const float StopSpeed = 0.25f;

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        if (deltaTime <= 0f) return;

        var transforms = SystemAPI.GetComponentLookup<LocalTransform>();
        var stretches = SystemAPI.GetComponentLookup<PostTransformMatrix>();
        var behaviors = SystemAPI.GetComponentLookup<NpcBehavior>(true);
        var feedbacks = SystemAPI.GetComponentLookup<NetUnitFeedback>(true);
        var flashes = SystemAPI.GetComponentLookup<HitFlash>(true);
        var deaths = SystemAPI.GetComponentLookup<RigidDeath>(true);
        var deathEffects = SystemAPI.GetComponentLookup<DeathEffect>(true);
        var motions = SystemAPI.GetComponentLookup<UnitMotion>(true);
        var playerActions = SystemAPI.GetComponentLookup<NetPlayerActions>(true);
        var formsOf = SystemAPI.GetComponentLookup<FormOf>(true);

        foreach (var (animatorRef, bones, entity) in SystemAPI.Query<RefRW<RigidAnimator>, DynamicBuffer<RigidBone>>().WithEntityAccess())
        {
            ref var animator = ref animatorRef.ValueRW;
            // Whose state it plays: its own, or a form's player's
            var unit = formsOf.HasComponent(entity) ? formsOf[entity].Player : entity;
            if (!animator.Animation.IsCreated || !transforms.HasComponent(unit)) continue;
            // A shattering body stands frozen in the pose it died in
            if (deathEffects.HasComponent(unit) && deathEffects[unit].Style == DeathStyle.Shatter) continue;
            ref var animation = ref animator.Animation.Value;

            var position = transforms[unit].Position;
            // In someone else's game the host's count comes with the ghost
            int attackCount = behaviors.HasComponent(unit) ? behaviors[unit].AttackCount : feedbacks.HasComponent(unit) ? feedbacks[unit].Attacks : 0;
            float flashTimer = flashes.HasComponent(unit) ? flashes[unit].Timer : 0f;
            var actions = playerActions.HasComponent(unit) ? playerActions[unit] : default;
            if (!animator.Started)
            {
                animator.Started = true;
                animator.LastPosition = position;
                animator.LastAttackCount = attackCount;
                animator.LastFlashTimer = flashTimer;
                animator.LastCasts = actions.Casts;
            }

            // Units: how fast UnitMoverSystem actually moved them; anything else from its position change
            float speed = motions.HasComponent(unit)
                ? math.length(motions[unit].Actual.xz)
                : math.length((position - animator.LastPosition).xz) / deltaTime;
            bool attacked = attackCount != animator.LastAttackCount;
            bool hit = flashTimer > animator.LastFlashTimer + 0.001f;
            animator.LastPosition = position;
            animator.LastAttackCount = attackCount;
            animator.LastFlashTimer = flashTimer;

            // A skill used since last frame: its clip (SkillClips), Fists of Thunder alternating hands
            var cast = actions.Casts != animator.LastCasts ? SkillClips.For((SkillType)actions.CastSkill) : RigidClip.Idle;
            if (cast == RigidClip.PunchL && actions.Casts % 2 == 0) cast = RigidClip.PunchR;
            // A model without the skill's clip (a bear) attacks instead
            if (cast != RigidClip.Idle && !animation.Has(cast)) cast = RigidClip.Attack;
            // Barrage bolts keep coming while it's on: they don't cut another clip (or the last bolt's) short
            if (cast == RigidClip.Shoot && PlayingOnce(ref animation, animator.Clip, animator.Time)) cast = RigidClip.Idle;
            animator.LastCasts = actions.Casts;
            bool winding = actions.Has(NetPlayerActions.Winding);
            // The loop of what the player is doing, or Idle for nothing held
            var held = actions.Has(NetPlayerActions.Dashing) ? RigidClip.Dash
                : actions.Has(NetPlayerActions.Spinning) ? RigidClip.Spin
                : actions.Has(NetPlayerActions.Rolling | NetPlayerActions.Flying | NetPlayerActions.Leaping) ? RigidClip.Tuck
                : actions.Has(NetPlayerActions.Guarding) ? RigidClip.Guard
                : actions.Has(NetPlayerActions.Channeling | NetPlayerActions.Hooking) ? RigidClip.Channel
                : RigidClip.Idle;

            var wanted = animator.Clip;
            bool restart = false;
            if (deaths.HasComponent(unit) && animation.Has(RigidClip.Death))
            {
                wanted = RigidClip.Death;
            }
            else if (held != RigidClip.Idle && animation.Has(held))
            {
                wanted = held;
            }
            else if (cast != RigidClip.Idle && animation.Has(cast))
            {
                wanted = cast;
                restart = true;
            }
            else if (hit && animation.Has(RigidClip.Hit))
            {
                wanted = RigidClip.Hit;
                restart = true;
            }
            else if (attacked && animation.Has(RigidClip.Attack))
            {
                wanted = RigidClip.Attack;
                restart = true;
            }
            else if (!PlayingOnce(ref animation, animator.Clip, animator.Time))
            {
                bool moving = speed > (animator.Clip == RigidClip.Move ? StopSpeed : MoveSpeed);
                wanted = winding && animation.Has(RigidClip.Cast) ? RigidClip.Cast
                    : moving && animation.Has(RigidClip.Move) ? RigidClip.Move : RigidClip.Idle;
            }

            if (wanted != animator.Clip || restart)
            {
                animator.FromClip = animator.Clip;
                animator.FromTime = animator.Time;
                animator.Clip = wanted;
                animator.Time = 0f;
                animator.Blend = 0f;
            }
            else
            {
                animator.Time += deltaTime;
            }
            animator.FromTime += deltaTime;
            animator.Blend = math.min(1f, animator.Blend + deltaTime / CrossFade);

            for (int b = 0; b < bones.Length && b < animation.BoneCount; b++)
            {
                var bone = bones[b].Value;
                if (!transforms.HasComponent(bone)) continue;
                var pose = Sample(ref animation, animator.Clip, animator.Time, b, out var stretch);
                if (animator.Blend < 1f && animation.Has(animator.FromClip))
                {
                    var from = Sample(ref animation, animator.FromClip, animator.FromTime, b, out var fromStretch);
                    pose.Position = math.lerp(from.Position, pose.Position, animator.Blend);
                    pose.Rotation = math.slerp(from.Rotation, pose.Rotation, animator.Blend);
                    pose.Scale = math.lerp(from.Scale, pose.Scale, animator.Blend);
                    stretch = math.lerp(fromStretch, stretch, animator.Blend);
                }
                transforms[bone] = pose;
                // Squash and stretch (RigidStretchBakingSystem gave the bones that have it a PostTransformMatrix)
                if (stretches.HasComponent(bone)) stretches[bone] = new PostTransformMatrix { Value = float4x4.Scale(stretch) };
            }
        }
    }

    // Clips that don't loop (attacks, hits, punches, skill casts) play to their end before the unit goes back to Idle or Move
    static bool PlayingOnce(ref RigidAnimationBlob animation, RigidClip clip, float time) =>
        animation.Has(clip) && !animation.Clips[(int)clip].Loop && time < animation.Clips[(int)clip].Length;

    static LocalTransform Sample(ref RigidAnimationBlob animation, RigidClip kind, float time, int bone, out float3 stretch)
    {
        stretch = new float3(1f);
        ref var clip = ref animation.Clips[(int)kind];
        if (clip.Frames <= 0) return LocalTransform.Identity;
        float t = clip.Loop && clip.Length > 0f ? time - math.floor(time / clip.Length) * clip.Length : math.min(time, clip.Length);
        float frame = math.min(t * clip.SampleRate, clip.Frames - 1);
        int a = (int)math.floor(frame);
        int b = math.min(a + 1, clip.Frames - 1);
        float f = frame - a;
        int count = animation.BoneCount;
        if (clip.Stretch.Length > 0) stretch = math.lerp(clip.Stretch[a * count + bone], clip.Stretch[b * count + bone], f);
        return new LocalTransform
        {
            Position = math.lerp(clip.Positions[a * count + bone], clip.Positions[b * count + bone], f),
            Rotation = math.slerp(clip.Rotations[a * count + bone], clip.Rotations[b * count + bone], f),
            Scale = math.lerp(clip.Scales[a * count + bone], clip.Scales[b * count + bone], f),
        };
    }
}

/// <summary>
/// Turns dying rigid models (CheckDeathSystem) into inert bodies playing their Death clip: they stop being targets,
/// bodies and AI, and their bars disappear. They sink into the ground at the end and are destroyed.
/// </summary>
public static class RigidDeathUtility
{
    const float Linger = 0.8f;      // Seconds the body stays after the clip ends
    public const float SinkTime = 0.6f;

    public static bool HasDeathClip(in RigidAnimator animator) =>
        animator.Animation.IsCreated && animator.Animation.Value.Has(RigidClip.Death);

    /// <summary>Seconds its Death clip lasts, 0 without one.</summary>
    public static float DeathClipLength(in RigidAnimator animator) =>
        HasDeathClip(animator) ? animator.Animation.Value.Clips[(int)RigidClip.Death].Length : 0f;

    /// <summary>The host: starts each unit's death, with its death effect (Style None: the plain death).</summary>
    public static void StartDying(EntityManager entityManager, NativeArray<Entity> entities, NativeArray<DeathEffect> effects)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            var entity = entities[i];
            float length = DeathClipLength(entityManager.GetComponentData<RigidAnimator>(entity));
            ShowDying(entityManager, entity, math.max(length, effects[i].BreakAt) + Linger, effects[i]);
        }

        entityManager.RemoveComponent(entities, new ComponentTypeSet(new FixedList128Bytes<ComponentType>
        {
            ComponentType.ReadWrite<Health>(),
            ComponentType.ReadWrite<HealthRegeneration>(),
            ComponentType.ReadWrite<HealthBarUI>(),
            ComponentType.ReadWrite<Enemy>(),
            ComponentType.ReadWrite<NpcBehavior>(),
            ComponentType.ReadWrite<EnemyMeleeAttack>(),
            ComponentType.ReadWrite<EnemySkillCast>(),
            ComponentType.ReadWrite<EnemySkillFire>(),
            ComponentType.ReadWrite<Steering>(),
        }));
        // Out of the physics world: nothing hits it, pushes it or stands on it
        entityManager.RemoveComponent(entities, new ComponentTypeSet(new FixedList128Bytes<ComponentType>
        {
            ComponentType.ReadWrite<PhysicsCollider>(),
            ComponentType.ReadWrite<PhysicsVelocity>(),
            ComponentType.ReadWrite<PhysicsMass>(),
            ComponentType.ReadWrite<PhysicsDamping>(),
            ComponentType.ReadWrite<PhysicsGravityFactor>(),
            ComponentType.ReadWrite<PhysicsWorldIndex>(),
        }));
    }

    /// <summary>
    /// The look of dying: its Death clip (RigidDeath, sinking and destroyed after timer), its death effect if it has a
    /// style (DeathEffectSystem) and no bars. All another machine shows of a host's dying unit, with a timer that doesn't
    /// end (NetUnitFeedbackApplySystem).
    /// </summary>
    public static void ShowDying(EntityManager entityManager, Entity entity, float timer, DeathEffect effect)
    {
        entityManager.AddComponentData(entity, new RigidDeath { Timer = timer });
        if (effect.Style != DeathStyle.None) entityManager.AddComponentData(entity, effect);
        if (!entityManager.HasComponent<HealthBarUI>(entity)) return;
        var bars = entityManager.GetComponentData<HealthBarUI>(entity);
        HideHierarchy(entityManager, bars.BarEntity);
        HideHierarchy(entityManager, bars.StickEntity);
    }

    static void HideHierarchy(EntityManager entityManager, Entity entity)
    {
        if (entity == Entity.Null || !entityManager.Exists(entity)) return;
        if (entityManager.HasComponent<MaterialMeshInfo>(entity) && !entityManager.HasComponent<DisableRendering>(entity))
            entityManager.AddComponent<DisableRendering>(entity);
        if (!entityManager.HasBuffer<Child>(entity)) return;
        var children = entityManager.GetBuffer<Child>(entity).ToNativeArray(Allocator.Temp);
        foreach (var child in children) HideHierarchy(entityManager, child.Value);
    }
}

/// <summary>Counts dying bodies down, sinks them into the ground for the last moment and then destroys them.</summary>
[UpdateInGroup(typeof(FeedbackSystemGroup))]
[UpdateBefore(typeof(RigidAnimationSystem))]
[BurstCompile]
public partial struct RigidDeathSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var done = new NativeList<Entity>(Allocator.Temp);
        foreach (var (death, transform, entity) in SystemAPI.Query<RefRW<RigidDeath>, RefRW<LocalTransform>>().WithNone<DestroyWithChildren>().WithEntityAccess())
        {
            death.ValueRW.Timer -= deltaTime;
            if (death.ValueRO.Timer < RigidDeathUtility.SinkTime)
                transform.ValueRW.Position.y -= deltaTime * 2f * transform.ValueRO.Scale / RigidDeathUtility.SinkTime;
            if (death.ValueRO.Timer <= 0f) done.Add(entity);
        }
        if (!done.IsEmpty) state.EntityManager.AddComponent<DestroyWithChildren>(done.AsArray());
    }
}
