using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

/// <summary>
/// Lightning Familiar: when ready and paid for, sends a lightning ball out in front of the caster that flies for Duration
/// seconds (LightningFamiliarBallSystem moves it). The cooldown starts at the cast.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SkillSystemGroup))]
public partial struct LightningFamiliarSystem : ISystem
{
    const float SpawnAhead = 0.8f;      // Meters in front of the caster
    const float FlyHeight = 1f;         // Meters above the caster's position

    uint _seed;

    // Not Burst: Environment.TickCount doesn't exist in Burst code in builds (crashes on start)
    public void OnCreate(ref SystemState state)
    {
        _seed = (uint)System.Environment.TickCount | 1u;
        state.RequireForUpdate<LightningFamiliar>();
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var commandBuffer = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);
        float deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (familiar, stats) in SystemAPI.Query<RefRW<LightningFamiliar>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            familiar.ValueRW.Elapsed = math.min(familiar.ValueRO.Elapsed + deltaTime, SkillUtil.Cooldown(familiar.ValueRO.Cooldown, stats.ValueRO.Value));
            familiar.ValueRW.ActiveRemaining = math.max(0f, familiar.ValueRO.ActiveRemaining - deltaTime);
        }

        foreach (var (familiar, localTransform, desiredDirection, resource, stats, skillBuffer, entity) in
                 SystemAPI.Query<RefRW<LightningFamiliar>, RefRO<LocalTransform>, RefRO<DesiredDirection>, RefRO<Resource>, RefRO<CalculatedStats>, DynamicBuffer<Skill>>()
                          .WithEntityAccess())
        {
            var f = familiar.ValueRO;
            if (f.Elapsed < SkillUtil.Cooldown(f.Cooldown, stats.ValueRO.Value)) continue;
            float cost = SkillUtil.Cost(f.ResourceCost, stats.ValueRO.Value);
            if (!SkillUtil.CanAfford(resource.ValueRO.CurrentValue, cost, stats.ValueRO)) continue;

            var forward = desiredDirection.ValueRO.Direction;
            var heading = math.normalizesafe(new float3(forward.x, 0f, forward.z), new float3(0f, 0f, 1f));
            var ball = commandBuffer.CreateEntity();
            commandBuffer.AddComponent(ball, new LocalTransform { Position = localTransform.ValueRO.Position + heading * SpawnAhead + new float3(0f, FlyHeight, 0f), Rotation = quaternion.LookRotationSafe(heading, math.up()), Scale = 1f });
            commandBuffer.AddComponent(ball, new LightningFamiliarBall
            {
                TimeRemaining = f.Duration, Speed = f.Speed, TurnRate = f.TurnRate, SeekRadius = f.SeekRadius, Damage = f.Damage,
                Heading = heading, TurnSign = 1f, Random = Random.CreateFromIndex(_seed++),
            });
            commandBuffer.AddComponent(ball, new Source { Entity = entity });

            familiar.ValueRW.Elapsed = 0f;
            familiar.ValueRW.ActiveRemaining = f.Duration;
            SystemAPI.GetBuffer<ResourceChanger>(entity).Add(new ResourceChanger { Value = -cost });
            SkillUtil.MarkUsed(skillBuffer, SkillType.LightningFamiliar);
        }

        // Report cooldown and the ball (after SkillActivationSystem's defaults)
        foreach (var (familiar, skillBuffer, stats) in SystemAPI.Query<RefRW<LightningFamiliar>, DynamicBuffer<Skill>, RefRO<CalculatedStats>>().WithOptions(EntityQueryOptions.IgnoreComponentEnabledState))
        {
            int index = -1;
            if (SkillUtil.FindSkill(skillBuffer, SkillType.LightningFamiliar, ref index))
            {
                ref var skill = ref skillBuffer.ElementAt(index);
                SkillUtil.ApplyCooldownReduction(ref skill, ref familiar.ValueRW.Elapsed);
                float cooldown = SkillUtil.Cooldown(familiar.ValueRO.Cooldown, stats.ValueRO.Value);
                skill.State.CooldownDuration = cooldown;
                skill.State.CooldownRemaining = math.max(0f, cooldown - familiar.ValueRO.Elapsed);
                skill.State.IsActive = familiar.ValueRO.ActiveRemaining > 0f;
            }
        }
    }
}

/// <summary>
/// Flies the Lightning Familiar's balls. Each heads for a random living enemy within SeekRadius of its caster (none: its
/// caster, without striking), turning at most TurnRate and only in its TurnSign direction, so it loops round to targets
/// behind it. Reaching its target it strikes it (a one-frame lightning attack on it), switches turn direction and picks
/// another enemy at random (not the one just hit, when there are others). With one enemy it loops one way, strikes, loops
/// the other way: a figure 8. It goes away when its time runs out or its caster is gone.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SkillSystemGroup))]
[UpdateAfter(typeof(LightningFamiliarSystem))]
public partial struct LightningFamiliarBallSystem : ISystem
{
    const float ReachMargin = 0.4f;     // Meters beyond the target's body radius that count as reaching it
    const float HitRadius = 0.3f;       // The strike, on the target's centre: little more than that enemy
    const float FlyHeight = 1f;         // Meters above the target (or caster) it flies at
    const float RearmTime = 0.3f;       // Seconds after a strike before the next
    const float SteadyAngle = 15f;      // Degrees off course it corrects the short way, whatever its turn direction
    const float InsideMargin = 0.4f;    // Meters inside its turning circle a target must be before it flies straight to get out (less is reached anyway)

    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<LightningFamiliarBall>();
        state.RequireForUpdate<PhysicsWorldSingleton>();
        state.RequireForUpdate<BeginInitializationEntityCommandBufferSystem.Singleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
        var commandBuffer = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);
        float deltaTime = SystemAPI.Time.DeltaTime;
        var enemyFilter = new CollisionFilter { BelongsTo = ~0u, CollidesWith = (uint)CollisionLayerHelper.AnyEnemy, GroupIndex = 0 };
        var hits = new NativeList<DistanceHit>(Allocator.Temp);
        var candidates = new NativeList<Entity>(Allocator.Temp);

        foreach (var (ball, transform, source, entity) in SystemAPI.Query<RefRW<LightningFamiliarBall>, RefRW<LocalTransform>, RefRO<Source>>()
                     .WithNone<DestroyWithChildren>().WithEntityAccess())
        {
            ref var b = ref ball.ValueRW;
            var caster = source.ValueRO.Entity;
            b.TimeRemaining -= deltaTime;
            b.Rearm = math.max(0f, b.Rearm - deltaTime);
            if (b.TimeRemaining <= 0f || !SystemAPI.HasComponent<LocalTransform>(caster))
            {
                commandBuffer.AddComponent<DestroyWithChildren>(entity);
                continue;
            }
            var casterPosition = SystemAPI.GetComponent<LocalTransform>(caster).Position;

            // A new target when it has none (or it died or wandered off)
            if (!IsValid(ref state, b.Target, casterPosition, b.SeekRadius))
                b.Target = PickTarget(ref state, world, hits, candidates, enemyFilter, casterPosition, b.SeekRadius, b.LastHit, ref b.Random);

            float3 goal = b.Target != Entity.Null ? SystemAPI.GetComponent<LocalTransform>(b.Target).Position : casterPosition;
            var position = transform.ValueRO.Position;

            // Turns only in its turn direction, except small corrections within SteadyAngle. A goal clearly inside its
            // turning circle (InsideMargin) can't be reached by turning: straight on until it isn't. A goal in front on its
            // turn side: along the arc that ends on it (curvature 2 * sideways offset / distance squared). Anything else
            // (behind, on the other side, or only just inside the circle): the full TurnRate its own way round
            var to = goal.xz - position.xz;
            if (math.lengthsq(to) > 1e-4f)
            {
                var heading = b.Heading.xz;
                float side = heading.x * to.y - heading.y * to.x;    // Counter-clockwise (left) positive
                float maxCurvature = math.radians(b.TurnRate) / math.max(b.Speed, 0.01f);
                float turnRadius = 1f / maxCurvature;
                var turnCentre = position.xz + new float2(-heading.y, heading.x) * b.TurnSign * turnRadius;
                float curvature = 2f * side / math.lengthsq(to);
                bool steady = math.abs(math.atan2(side, math.dot(heading, to))) < math.radians(SteadyAngle);
                if (steady) curvature = math.clamp(curvature, -maxCurvature, maxCurvature);
                else if (math.distance(goal.xz, turnCentre) < turnRadius - InsideMargin) curvature = 0f;
                else if (math.dot(heading, to) <= 0f || curvature * b.TurnSign < 0f || curvature * b.TurnSign > maxCurvature) curvature = b.TurnSign * maxCurvature;
                float turn = curvature * b.Speed * deltaTime;
                float cos = math.cos(turn), sin = math.sin(turn);
                b.Heading = math.normalizesafe(new float3(heading.x * cos - heading.y * sin, 0f, heading.x * sin + heading.y * cos), b.Heading);
            }

            position += b.Heading * b.Speed * deltaTime;
            position.y = math.lerp(position.y, goal.y + FlyHeight, math.saturate(deltaTime * 4f));
            transform.ValueRW.Position = position;
            transform.ValueRW.Rotation = quaternion.LookRotationSafe(b.Heading, math.up());

            // Reaching the target: strike it, switch turn direction, pick another
            if (b.Target == Entity.Null || b.Rearm > 0f) continue;
            float bodyRadius = SystemAPI.HasComponent<Steering>(b.Target) ? SystemAPI.GetComponent<Steering>(b.Target).Radius : 0.5f;
            if (math.distance(position.xz, goal.xz) > bodyRadius + ReachMargin) continue;

            var strike = commandBuffer.CreateEntity();
            commandBuffer.AddComponent(strike, new LocalTransform { Position = goal, Rotation = quaternion.identity, Scale = 1f });
            commandBuffer.AddComponent(strike, new Attack { Origin = DamageLabel.LightningFamiliar, Damage = b.Damage, Type = DamageType.Lightning, Radius = HitRadius, DamageHierarchy = DamageHierarchy.Main });
            commandBuffer.AddComponent(strike, new Source { Entity = caster });
            commandBuffer.AddComponent(strike, new AttackTarget { TargetType = TargetType.Enemy });
            commandBuffer.AddComponent(strike, new InitializeFromSource());
            commandBuffer.AddComponent(strike, new DestroyWithChildren());   // A single-frame hit

            b.TurnSign = -b.TurnSign;
            b.Rearm = RearmTime;
            b.LastHit = b.Target;
            b.Target = PickTarget(ref state, world, hits, candidates, enemyFilter, casterPosition, b.SeekRadius, b.LastHit, ref b.Random);
        }
    }

    bool IsValid(ref SystemState state, Entity target, float3 casterPosition, float seekRadius)
    {
        if (target == Entity.Null || !SystemAPI.HasComponent<Health>(target) || !SystemAPI.HasComponent<LocalTransform>(target)) return false;
        if (SystemAPI.GetComponent<Health>(target).CurrentValue <= 0f) return false;
        return math.distance(SystemAPI.GetComponent<LocalTransform>(target).Position.xz, casterPosition.xz) <= seekRadius * 1.25f;
    }

    // A random living enemy within seekRadius of the caster, not the one just hit unless it's the only one; Entity.Null for none
    Entity PickTarget(ref SystemState state, in CollisionWorld world, NativeList<DistanceHit> hits, NativeList<Entity> candidates, CollisionFilter filter,
                      float3 casterPosition, float seekRadius, Entity lastHit, ref Random random)
    {
        hits.Clear();
        candidates.Clear();
        world.OverlapSphere(casterPosition, seekRadius, ref hits, filter);
        bool lastHitThere = false;
        foreach (var hit in hits)
        {
            if (candidates.Contains(hit.Entity) || !SystemAPI.HasComponent<Health>(hit.Entity) || !SystemAPI.HasComponent<LocalTransform>(hit.Entity)) continue;
            if (SystemAPI.GetComponent<Health>(hit.Entity).CurrentValue <= 0f) continue;
            if (hit.Entity == lastHit) { lastHitThere = true; continue; }
            candidates.Add(hit.Entity);
        }
        if (candidates.Length > 0) return candidates[random.NextInt(candidates.Length)];
        return lastHitThere ? lastHit : Entity.Null;
    }
}
