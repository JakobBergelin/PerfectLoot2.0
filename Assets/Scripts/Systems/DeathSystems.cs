using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Rendering;
using Unity.Transforms;

/// <summary>
/// Plays each dying enemy's DeathEffect, on every machine: when it starts, gathers the body's meshes (DeathPart), gives them
/// a DeathLook and shakes the camera for a kill by this machine's players (a boss shakes and pulses). Then ramps the look:
/// a white flash for every style, ice for Shatter, char from the edges for Burn. BreakAt seconds after dying it breaks:
/// every mesh is copied into a DeathPiece flying off along the hit and outward, and the body itself is hidden (the host
/// destroys it later, RigidDeathSystem). Past DeathConfig.MaxPieces only the biggest meshes become pieces.
/// </summary>
[UpdateInGroup(typeof(FeedbackSystemGroup))]
[UpdateBefore(typeof(RigidAnimationSystem))]
[BurstCompile]
public partial struct DeathEffectSystem : ISystem
{
    EntityQuery _starting, _pieces;
    uint _frame;

    public void OnCreate(ref SystemState state)
    {
        _starting = SystemAPI.QueryBuilder().WithAll<DeathEffect>().WithNone<DeathPart>().Build();
        _pieces = SystemAPI.QueryBuilder().WithAll<DeathPiece>().Build();
        state.RequireForUpdate<DeathConfig>();
        state.RequireForUpdate<PhysicsWorldSingleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var config = SystemAPI.GetSingleton<DeathConfig>();
        float deltaTime = SystemAPI.Time.DeltaTime;
        _frame++;
        if (!_starting.IsEmpty) Start(ref state, config);

        var toBreak = new NativeList<Entity>(Allocator.Temp);
        var looks = SystemAPI.GetComponentLookup<DeathLook>();
        foreach (var (effect, parts, entity) in SystemAPI.Query<RefRW<DeathEffect>, DynamicBuffer<DeathPart>>().WithEntityAccess())
        {
            if (effect.ValueRO.Broken) continue;
            effect.ValueRW.Elapsed += deltaTime;
            var look = Look(config, effect.ValueRO);
            foreach (var part in parts)
                if (looks.HasComponent(part.Value)) looks[part.Value] = new DeathLook { Value = look };
            if (effect.ValueRO.Elapsed >= effect.ValueRO.BreakAt) toBreak.Add(entity);
        }
        if (toBreak.IsEmpty) return;

        var physics = SystemAPI.GetSingleton<PhysicsWorldSingleton>();
        int room = config.MaxPieces - _pieces.CalculateEntityCount();
        var random = Random.CreateFromIndex(_frame);
        foreach (var entity in toBreak) room -= Break(ref state, config, physics, entity, room, ref random);
    }

    /// <summary>The look at this moment: x ice, y char, w flash (DeathLook).</summary>
    static float4 Look(in DeathConfig config, in DeathEffect effect)
    {
        float t = effect.Elapsed;
        float flash = config.FlashTime > 0f ? config.FlashStrength * math.saturate(1f - t / config.FlashTime) : 0f;
        float ice = effect.Style == DeathStyle.Shatter ? math.saturate(t / math.max(config.IceTime, 1e-3f)) : 0f;
        // Past 1 the ember edge has burnt through too
        float burn = effect.Style == DeathStyle.Burn ? 1.15f * math.saturate(t / math.max(effect.BreakAt, 1e-3f)) : 0f;
        return new float4(ice, burn, 0f, flash);
    }

    void Start(ref SystemState state, in DeathConfig config)
    {
        var entityManager = state.EntityManager;
        var entities = _starting.ToEntityArray(Allocator.Temp);
        var players = SystemAPI.GetComponentLookup<Player>(true);
        var remotes = SystemAPI.GetComponentLookup<RemotePlayer>(true);
        var focuses = SystemAPI.GetComponentLookup<CameraFocus>(true);
        float shake = 0f, pulse = 0f;
        foreach (var entity in entities)
        {
            var effect = entityManager.GetComponentData<DeathEffect>(entity);
            if (!players.HasComponent(effect.Killer) || remotes.HasComponent(effect.Killer)) continue;
            bool boss = focuses.HasComponent(entity);
            shake = math.max(shake, boss ? config.BossKillShake : effect.Strong ? config.StrongKillShake : config.KillShake);
            if (boss) pulse = 1f;
        }

        var parts = new NativeList<Entity>(Allocator.Temp);
        var stack = new NativeList<Entity>(Allocator.Temp);
        foreach (var entity in entities)
        {
            var effect = entityManager.GetComponentData<DeathEffect>(entity);
            // Every visible mesh below the root (bones and what they carry; the bars are hidden already)
            parts.Clear();
            stack.Clear();
            stack.Add(entity);
            while (stack.Length > 0)
            {
                var current = stack[stack.Length - 1];
                stack.RemoveAt(stack.Length - 1);
                if (current != entity && entityManager.HasComponent<MaterialMeshInfo>(current) && !entityManager.HasComponent<DisableRendering>(current))
                    parts.Add(current);
                if (!entityManager.HasBuffer<Child>(current)) continue;
                foreach (var child in entityManager.GetBuffer<Child>(current)) stack.Add(child.Value);
            }

            entityManager.AddComponent<DeathLook>(parts.AsArray());
            var buffer = entityManager.AddBuffer<DeathPart>(entity);
            foreach (var part in parts) buffer.Add(new DeathPart { Value = part });
            effect.Started = true;
            entityManager.SetComponentData(entity, effect);
        }

        if (shake <= 0f) return;
        foreach (var follow in SystemAPI.Query<RefRW<CameraFollow>>())
        {
            follow.ValueRW.Trauma = math.max(follow.ValueRO.Trauma, shake);
            follow.ValueRW.Pulse = math.max(follow.ValueRO.Pulse, pulse);
        }
    }

    // Copies the body's meshes into flying pieces (at most room of them, the biggest first) and hides the body. Returns
    // how many pieces it made
    static int Break(ref SystemState state, in DeathConfig config, in PhysicsWorldSingleton physics, Entity entity, int room, ref Random random)
    {
        var entityManager = state.EntityManager;
        var effect = entityManager.GetComponentData<DeathEffect>(entity);
        effect.Broken = true;
        entityManager.SetComponentData(entity, effect);
        var parts = entityManager.GetBuffer<DeathPart>(entity).ToNativeArray(Allocator.Temp);
        var root = entityManager.GetComponentData<LocalToWorld>(entity).Position;
        var feel = DeathPieces.Feel(entityManager.HasComponent<UnitVfx>(entity) ? entityManager.GetComponentData<UnitVfx>(entity).Material : DeathMaterial.Flesh);
        var look = entityManager.HasComponent<DeathLook>(parts.Length > 0 ? parts[0].Value : Entity.Null) ? entityManager.GetComponentData<DeathLook>(parts[0].Value).Value : float4.zero;

        // The biggest meshes first, when there's no room for all
        var order = new NativeArray<float2>(parts.Length, Allocator.Temp);     // x: size, y: index
        for (int i = 0; i < parts.Length; i++)
        {
            var extents = entityManager.HasComponent<RenderBounds>(parts[i].Value) ? entityManager.GetComponentData<RenderBounds>(parts[i].Value).Value.Extents : new float3(0.1f);
            order[i] = new float2(extents.x * extents.y * extents.z, i);
        }
        if (room < parts.Length) order.Sort(new BiggestFirst());
        int count = math.clamp(room, 0, parts.Length);

        var removed = new ComponentTypeSet(new FixedList128Bytes<ComponentType>
        {
            ComponentType.ReadWrite<Parent>(),
            ComponentType.ReadWrite<PreviousParent>(),
            ComponentType.ReadWrite<Child>(),
            ComponentType.ReadWrite<Unity.NetCode.GhostChildEntity>(),
        });
        bool burn = effect.Style == DeathStyle.Burn;
        float spread = effect.Style == DeathStyle.Shatter ? 1.4f : burn ? 0.35f : 1f;    // Ice bursts, ash crumbles
        var along = new float3(effect.Direction.x, 0f, effect.Direction.y);
        for (int n = 0; n < count; n++)
        {
            var part = parts[(int)order[n].y].Value;
            var world = entityManager.GetComponentData<LocalToWorld>(part);
            var bounds = entityManager.HasComponent<RenderBounds>(part) ? entityManager.GetComponentData<RenderBounds>(part).Value : new AABB { Extents = new float3(0.1f) };
            float scale = math.length(world.Value.c0.xyz);
            var rotation = world.Rotation;
            var center = world.Position + math.mul(rotation, bounds.Center * scale);

            var piece = entityManager.Instantiate(part);
            entityManager.RemoveComponent(piece, removed);
            entityManager.SetComponentData(piece, LocalTransform.FromPositionRotationScale(world.Position, rotation, scale));

            var outward = math.normalizesafe((center - root).xz, random.NextFloat2Direction());
            var velocity = along * effect.Speed * random.NextFloat(0.75f, 1.25f)
                + new float3(outward.x, 0f, outward.y) * config.BaseSpeed * random.NextFloat(0.5f, 1.2f)
                + new float3(0f, config.Lift * random.NextFloat(0.6f, 1.2f) + effect.Speed * config.LiftShare, 0f);
            velocity *= spread * feel.Fling;
            float life = burn ? config.AshLife * random.NextFloat(0.8f, 1.2f) : config.PieceLife * random.NextFloat(0.85f, 1.15f) * feel.Life;
            entityManager.AddComponentData(piece, new DeathPiece
            {
                Velocity = velocity,
                SpinAxis = random.NextFloat3Direction(),
                SpinSpeed = config.Spin * random.NextFloat(0.3f, 1f) * (burn ? 0.3f : 1f),
                Center = bounds.Center,
                Radius = math.csum(bounds.Extents) / 3f * scale * 0.8f,
                Ground = DeathPieces.FindGround(physics, center),
                Hold = effect.Strong && effect.Style == DeathStyle.BreakApart ? config.KillPause : 0f,
                Life = life,
                ShrinkTime = burn ? life : math.min(config.ShrinkTime, life),
                Scale = scale,
                Bounce = feel.Bounce,
                Gravity = feel.Gravity,
                Probe = center.xz,
            });
            if (entityManager.HasComponent<DeathLook>(piece)) entityManager.SetComponentData(piece, new DeathLook { Value = look });
            else entityManager.AddComponentData(piece, new DeathLook { Value = look });
        }

        // The body itself is gone (its meshes; the host removes the entity once RigidDeath ends)
        var hidden = new NativeList<Entity>(parts.Length, Allocator.Temp);
        foreach (var part in parts) if (!entityManager.HasComponent<DisableRendering>(part.Value)) hidden.Add(part.Value);
        entityManager.AddComponent<DisableRendering>(hidden.AsArray());
        return count;
    }

    struct BiggestFirst : System.Collections.Generic.IComparer<float2>
    {
        public int Compare(float2 a, float2 b) => b.x.CompareTo(a.x);
    }
}

/// <summary>
/// Moves the DeathPieces of broken bodies: they hang still for their Hold, then fly with gravity and spin around their
/// centre, bounce off the ground and slide to a stop, fade their death flash, shrink away at the end of their Life and
/// are destroyed. The ground under a piece is probed again whenever it has moved a meter, so pieces follow slopes and
/// fall off edges.
/// </summary>
[UpdateInGroup(typeof(FeedbackSystemGroup))]
[UpdateAfter(typeof(DeathEffectSystem))]
[BurstCompile]
public partial struct DeathPieceSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<DeathConfig>();
        state.RequireForUpdate<PhysicsWorldSingleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var config = SystemAPI.GetSingleton<DeathConfig>();
        var physics = SystemAPI.GetSingleton<PhysicsWorldSingleton>();
        float deltaTime = SystemAPI.Time.DeltaTime;
        float flashFade = config.FlashTime > 0f ? config.FlashStrength / config.FlashTime : 100f;
        var done = new NativeList<Entity>(Allocator.Temp);

        foreach (var (pieceRef, transform, look, entity) in SystemAPI.Query<RefRW<DeathPiece>, RefRW<LocalTransform>, RefRW<DeathLook>>().WithEntityAccess())
        {
            ref var piece = ref pieceRef.ValueRW;
            piece.Age += deltaTime;
            look.ValueRW.Value.w = math.max(0f, look.ValueRO.Value.w - flashFade * deltaTime);
            if (piece.Age >= piece.Life) { done.Add(entity); continue; }
            if (piece.Age < piece.Hold) continue;

            float size = math.saturate((piece.Life - piece.Age) / math.max(piece.ShrinkTime, 1e-3f));
            float scale = piece.Scale * size;
            var rotation = transform.ValueRO.Rotation;
            var center = transform.ValueRO.Position + math.mul(rotation, piece.Center * transform.ValueRO.Scale);

            piece.Velocity.y -= piece.Gravity * deltaTime;
            center += piece.Velocity * deltaTime;
            if (math.distancesq(center.xz, piece.Probe) > 1f)
            {
                piece.Ground = DeathPieces.FindGround(physics, center);
                piece.Probe = center.xz;
            }
            float bottom = piece.Ground + piece.Radius * size;
            if (center.y < bottom)
            {
                center.y = bottom;
                if (piece.Velocity.y < -1f)
                {
                    // A bounce: it loses most of its speed and spin
                    piece.Velocity.y = -piece.Velocity.y * piece.Bounce;
                    piece.Velocity.xz *= 0.6f;
                    piece.SpinSpeed *= 0.6f;
                }
                else
                {
                    // Lying on the ground: it slides to a stop
                    float friction = math.max(0f, 1f - 6f * deltaTime);
                    piece.Velocity = new float3(piece.Velocity.x * friction, 0f, piece.Velocity.z * friction);
                    piece.SpinSpeed *= friction;
                }
            }

            rotation = math.normalize(math.mul(quaternion.AxisAngle(piece.SpinAxis, piece.SpinSpeed * deltaTime), rotation));
            transform.ValueRW = LocalTransform.FromPositionRotationScale(center - math.mul(rotation, piece.Center * scale), rotation, scale);
        }
        if (!done.IsEmpty) state.EntityManager.DestroyEntity(done.AsArray());
    }
}

public static class DeathPieces
{
    public struct Material
    {
        public float Bounce;    // Share of its falling speed it bounces back up with
        public float Gravity;   // m/s²
        public float Fling;     // Times the speed it flies off with
        public float Life;      // Times how long it lies around
    }

    /// <summary>How a body's parts fall, by what it's made of: bones clatter, stone thuds, slime splats, spirits drift.</summary>
    public static Material Feel(DeathMaterial material) => material switch
    {
        DeathMaterial.Bone => new Material { Bounce = 0.45f, Gravity = 22f, Fling = 1.1f, Life = 1f },
        DeathMaterial.Stone => new Material { Bounce = 0.15f, Gravity = 28f, Fling = 0.7f, Life = 1.2f },
        DeathMaterial.Slime => new Material { Bounce = 0f, Gravity = 18f, Fling = 0.8f, Life = 0.8f },
        DeathMaterial.Spirit => new Material { Bounce = 0.2f, Gravity = 3f, Fling = 0.6f, Life = 0.5f },
        _ => new Material { Bounce = 0.25f, Gravity = 20f, Fling = 1f, Life = 1f },
    };

    const float ProbeUp = 1.5f, ProbeDown = 8f;

    /// <summary>The ground's height under position, or far below when there is none (the piece falls away).</summary>
    public static float FindGround(in PhysicsWorldSingleton physics, float3 position)
    {
        var input = new RaycastInput
        {
            Start = position + new float3(0f, ProbeUp, 0f),
            End = position - new float3(0f, ProbeDown, 0f),
            Filter = ProjectileUtil.GroundFilter,
        };
        return physics.CastRay(input, out var hit) ? hit.Position.y : -1000f;
    }
}
