using LevelGeneration;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Physics;
using Unity.Transforms;

// The elements on water (the level's WaterGrid): Cold chills water like a unit, three times as fast, and at max stacks it
// freezes into walkable ice for the Frozen duration; Poison infects it, the infection grows and clears at random at its
// edges, as its body of water's mood leans, and poisons every unit near it; Lightning conducts through it (LightningSystem).
// The host simulates; each change it makes to a cell goes to the clients (WaterCellRpc), who count the chill, ice and
// flash timers down themselves and build the same ice. Poison only changes by the host's word.

/// <summary>Cells an attack has already chilled or infected, so it only does each once (as it hits each unit once).</summary>
public struct WaterTouched : IBufferElementData
{
    public int Cell;
}

/// <summary>On the WaterGrid entity: cells whose state the host changed this frame, for the clients (WaterSyncSendSystem).</summary>
public struct WaterChanged : IBufferElementData
{
    public int Cell;
}

/// <summary>The host to the clients: a water cell's state after a change. Chill, ice and flash count down on every machine.</summary>
public struct WaterCellRpc : IRpcCommand
{
    public int Cell;
    public half Frozen;
    public byte Infected;
    public half Shock;
    public short Chill;
}

/// <summary>The host to the clients: a body of water conducted a lightning charge (LightningSystem), for its flash.</summary>
public struct WaterShockRpc : IRpcCommand
{
    public int Body;
}

public static class WaterElements
{
    /// <summary>
    /// The host: chills a water cell by a cold hit's damage, freezing it at max stacks (like EffectApply.AddChill on a unit).
    /// An occupied cell (an enemy in it) stays at max stacks without freezing.
    /// </summary>
    public static void Chill(ref WaterCell cell, float damage, bool occupied, in StatusEffectConfig settings)
    {
        if (!cell.IsWater || cell.Frozen > 0f) return;
        int stacks = math.max(1, (int)math.round(damage * settings.ChilledDamageMultiplier * settings.WaterChillMultiplier));
        cell.Chill = math.min(settings.ChillMaxStacks, cell.Chill + stacks);
        cell.ChillTime = settings.ChillDuration;
        if (cell.Chill < settings.ChillMaxStacks || occupied) return;
        cell.Chill = 0;
        cell.ChillTime = 0f;
        cell.Frozen = settings.FrozenDuration * settings.WaterFrozenMultiplier;
    }

    /// <summary>The host: infects a water cell (ice can't be). True when it was clean, so the clients need to hear of it.</summary>
    public static bool Infect(ref WaterCell cell, Entity source)
    {
        if (!cell.IsWater || cell.Frozen > 0f) return false;
        cell.InfectedBy = source;
        if (cell.Infected) return false;
        cell.Infected = true;
        return true;
    }

    /// <summary>Fills cells with every cell within radius of a world position (at least the cell it's in).</summary>
    public static void ForCellsIn(in WaterGrid grid, float3 position, float radius, ref NativeList<int> cells)
    {
        cells.Clear();
        float reach = radius + grid.CellSize * 0.5f;
        int2 from = (int2)math.floor((position.xz - reach - grid.Origin) / grid.CellSize);
        int2 to = (int2)math.floor((position.xz + reach - grid.Origin) / grid.CellSize);
        for (int y = math.max(0, from.y); y <= math.min(grid.Height - 1, to.y); y++)
            for (int x = math.max(0, from.x); x <= math.min(grid.Width - 1, to.x); x++)
            {
                float2 center = grid.Origin + (new float2(x, y) + 0.5f) * grid.CellSize;
                if (math.distance(center, position.xz) <= reach) cells.Add(x + y * grid.Width);
            }
    }
}

/// <summary>
/// The host: cold and poison attacks over water. Each Attack chills (Cold) or infects (Poison) every water cell within its
/// radius once (WaterTouched), so a projectile flying over a river leaves a trail. Periodic attacks and hazards do it
/// again every Hazard tick, as their damage comes in ticks. The attack's element is the one after conversion.
/// </summary>
[UpdateInGroup(typeof(AttackSystemGroup))]
[UpdateAfter(typeof(AttackSystem))]
public partial class WaterAttackSystem : SystemBase
{
    float _tick;

    protected override void OnCreate()
    {
        RequireForUpdate<WaterGrid>();
        RequireForUpdate<StatusEffectConfig>();
    }

    protected override void OnUpdate()
    {
        var settings = SystemAPI.GetSingleton<StatusEffectConfig>();
        var gridEntity = SystemAPI.GetSingletonEntity<WaterGrid>();
        var grid = SystemAPI.GetComponent<WaterGrid>(gridEntity);
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        var changed = SystemAPI.GetBuffer<WaterChanged>(gridEntity);
        var bodies = SystemAPI.GetBuffer<WaterBody>(gridEntity);
        var near = new NativeList<int>(Allocator.Temp);
        var untouched = new NativeList<Entity>(Allocator.Temp);
        var firstCells = new NativeList<int2>(Allocator.Temp);   // (attack index in untouched, cell)
        // Cells with an enemy in them don't freeze (a Swimmer keeps its water open)
        var occupied = new NativeHashSet<int>(16, Allocator.Temp);
        foreach (var (transform, steering) in SystemAPI.Query<RefRO<LocalTransform>, RefRO<Steering>>().WithAll<Enemy>())
        {
            WaterElements.ForCellsIn(grid, transform.ValueRO.Position, steering.ValueRO.Radius, ref near);
            foreach (int index in near) occupied.Add(index);
        }

        foreach (var (attack, transform, entity) in SystemAPI.Query<RefRO<Attack>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            var type = attack.ValueRO.Type;
            if ((type != DamageType.Cold && type != DamageType.Poison) || attack.ValueRO.Damage <= 0f) continue;
            WaterElements.ForCellsIn(grid, transform.ValueRO.Position, math.max(attack.ValueRO.Radius, 0.3f), ref near);
            bool hasTouched = SystemAPI.HasBuffer<WaterTouched>(entity);
            var source = SystemAPI.HasComponent<Source>(entity) ? SystemAPI.GetComponent<Source>(entity).Entity : Entity.Null;
            foreach (int index in near)
            {
                if (!cells[index].IsWater || Touched(entity, hasTouched, index)) continue;
                if (hasTouched) SystemAPI.GetBuffer<WaterTouched>(entity).Add(new WaterTouched { Cell = index });
                else
                {
                    if (untouched.Length == 0 || untouched[untouched.Length - 1] != entity) untouched.Add(entity);
                    firstCells.Add(new int2(untouched.Length - 1, index));
                }
                Hit(ref cells, ref changed, bodies, occupied, index, type, attack.ValueRO.Damage, source, settings);
            }
        }
        for (int i = 0; i < untouched.Length; i++) EntityManager.AddBuffer<WaterTouched>(untouched[i]);
        foreach (var first in firstCells)
            EntityManager.GetBuffer<WaterTouched>(untouched[first.x]).Add(new WaterTouched { Cell = first.y });

        // Damage in ticks: periodic attacks and hazards, every Hazard tick
        _tick -= SystemAPI.Time.DeltaTime;
        if (_tick > 0f) return;
        _tick += HazardSystem.TickInterval;
        if (_tick <= 0f) _tick = HazardSystem.TickInterval;
        cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        changed = SystemAPI.GetBuffer<WaterChanged>(gridEntity);
        bodies = SystemAPI.GetBuffer<WaterBody>(gridEntity);
        foreach (var (periodic, transform, entity) in SystemAPI.Query<RefRO<PeriodicAttack>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            var source = SystemAPI.HasComponent<Source>(entity) ? SystemAPI.GetComponent<Source>(entity).Entity : Entity.Null;
            TickArea(ref cells, ref changed, bodies, occupied, grid, ref near, transform.ValueRO.Position, periodic.ValueRO.Radius, periodic.ValueRO.Type,
                     periodic.ValueRO.DamagePerSecond * HazardSystem.TickInterval, source, settings);
        }
        foreach (var (hazard, transform, entity) in SystemAPI.Query<RefRO<Hazard>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            var source = SystemAPI.HasComponent<Source>(entity) ? SystemAPI.GetComponent<Source>(entity).Entity : Entity.Null;
            TickArea(ref cells, ref changed, bodies, occupied, grid, ref near, transform.ValueRO.Position, hazard.ValueRO.Radius, hazard.ValueRO.Type,
                     hazard.ValueRO.DamagePerSecond * HazardSystem.TickInterval, source, settings);
        }
    }

    bool Touched(Entity attack, bool hasTouched, int cell)
    {
        if (!hasTouched) return false;
        foreach (var touched in SystemAPI.GetBuffer<WaterTouched>(attack))
            if (touched.Cell == cell) return true;
        return false;
    }

    static void TickArea(ref DynamicBuffer<WaterCell> cells, ref DynamicBuffer<WaterChanged> changed, DynamicBuffer<WaterBody> bodies, NativeHashSet<int> occupied, in WaterGrid grid, ref NativeList<int> near,
                         float3 position, float radius, DamageType type, float damage, Entity source, in StatusEffectConfig settings)
    {
        if ((type != DamageType.Cold && type != DamageType.Poison) || damage <= 0f) return;
        WaterElements.ForCellsIn(grid, position, math.max(radius, 0.3f), ref near);
        foreach (int index in near)
            if (cells[index].IsWater) Hit(ref cells, ref changed, bodies, occupied, index, type, damage, source, settings);
    }

    static void Hit(ref DynamicBuffer<WaterCell> cells, ref DynamicBuffer<WaterChanged> changed, DynamicBuffer<WaterBody> bodies, NativeHashSet<int> occupied, int index, DamageType type, float damage,
                    Entity source, in StatusEffectConfig settings)
    {
        ref var cell = ref cells.ElementAt(index);
        if (type == DamageType.Cold) WaterElements.Chill(ref cell, damage, occupied.Contains(index), settings);
        else
        {
            if (cell.Frozen > 0f) return;
            // A poison hit lifts its body's mood, so poisoning it again keeps it going
            ref var body = ref bodies.ElementAt(cell.Body);
            body.Mood = math.max(body.Mood, settings.WaterMoodStart);
            if (!WaterElements.Infect(ref cell, source)) return;
        }
        changed.Add(new WaterChanged { Cell = index });
    }
}

/// <summary>
/// The host: water cells over time. Chill wears off after Chill Duration without cold and frozen cells thaw. Poison
/// grows and clears at its edges, at random moments: across each edge of poisoned water it spreads into clean water at
/// Water Spread Rate times its body's mood, or the poisoned cell clears at the rate times one minus the mood (shore and
/// ice count as edges for clearing, so even a fully poisoned body can clear). A poisoned body's mood wanders at random
/// each second (Water Mood Swing), leaning down (Water Mood Lean), so an outbreak can die out or take the whole body, and
/// always ends. Every unit (players, companions, enemies) within Water Poison Range of infected water is poisoned, by
/// whoever infected it. Ice neither spreads, clears nor poisons.
/// </summary>
[UpdateInGroup(typeof(EffectSystemGroup))]
[BurstCompile]
public partial struct WaterCellSystem : ISystem
{
    float _walk, _poison;
    Random _random;

    public void OnCreate(ref SystemState state)
    {
        _random = Random.CreateFromIndex((uint)System.Environment.TickCount);
        state.RequireForUpdate<WaterGrid>();
        state.RequireForUpdate<StatusEffectConfig>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var settings = SystemAPI.GetSingleton<StatusEffectConfig>();
        var gridEntity = SystemAPI.GetSingletonEntity<WaterGrid>();
        var grid = SystemAPI.GetComponent<WaterGrid>(gridEntity);
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        var bodies = SystemAPI.GetBuffer<WaterBody>(gridEntity);
        var changed = SystemAPI.GetBuffer<WaterChanged>(gridEntity);
        float deltaTime = SystemAPI.Time.DeltaTime;
        var poisonedBodies = new NativeArray<bool>(bodies.Length, Allocator.Temp);
        bool anyInfected = false;

        for (int i = 0; i < cells.Length; i++)
        {
            ref var cell = ref cells.ElementAt(i);
            if (!cell.IsWater) continue;
            WaterTimers.Tick(ref cell, deltaTime);
            if (!cell.Infected) continue;
            anyInfected = true;
            poisonedBodies[cell.Body] = true;
        }

        // Each poisoned body's mood wanders every second; a clean one forgets it
        _walk -= deltaTime;
        if (_walk <= 0f)
        {
            _walk += 1f;
            for (int b = 0; b < bodies.Length; b++)
            {
                ref var body = ref bodies.ElementAt(b);
                body.Mood = poisonedBodies[b]
                    ? math.saturate(body.Mood + _random.NextFloat(-settings.WaterMoodSwing, settings.WaterMoodSwing) - settings.WaterMoodLean)
                    : 0f;
            }
        }
        if (!anyInfected) return;

        // Growing and clearing at the edges of the poison
        var spreads = new NativeList<int2>(Allocator.Temp);     // (cell, from)
        var clears = new NativeList<int>(Allocator.Temp);
        for (int i = 0; i < cells.Length; i++)
        {
            var cell = cells[i];
            if (!cell.Infected || cell.Frozen > 0f) continue;
            float mood = bodies[cell.Body].Mood;
            float grow = 1f - math.exp(-settings.WaterSpreadRate * mood * deltaTime);
            float clear = 1f - math.exp(-settings.WaterSpreadRate * (1f - mood) * deltaTime);
            int x = i % grid.Width, y = i / grid.Width;
            bool cleared = false;
            Edge(cells, i, x > 0 ? i - 1 : -1, grow, clear, ref cleared, spreads, clears);
            Edge(cells, i, x < grid.Width - 1 ? i + 1 : -1, grow, clear, ref cleared, spreads, clears);
            Edge(cells, i, y > 0 ? i - grid.Width : -1, grow, clear, ref cleared, spreads, clears);
            Edge(cells, i, y < grid.Height - 1 ? i + grid.Width : -1, grow, clear, ref cleared, spreads, clears);
        }
        foreach (int index in clears)
        {
            ref var cell = ref cells.ElementAt(index);
            cell.Infected = false;
            cell.InfectedBy = Entity.Null;
            changed.Add(new WaterChanged { Cell = index });
        }
        foreach (var spread in spreads)
            if (WaterElements.Infect(ref cells.ElementAt(spread.x), cells[spread.y].InfectedBy))
                changed.Add(new WaterChanged { Cell = spread.x });

        // Poisoning every unit near infected water, every Hazard tick
        _poison -= deltaTime;
        if (_poison > 0f) return;
        _poison += HazardSystem.TickInterval;
        var poisoned = SystemAPI.GetComponentLookup<Poisoned>();
        var near = new NativeList<int>(Allocator.Temp);
        foreach (var (health, transform, entity) in SystemAPI.Query<RefRO<Health>, RefRO<LocalTransform>>().WithNone<RigidDeath>().WithEntityAccess())
        {
            if (health.ValueRO.CurrentValue <= 0f || !poisoned.HasComponent(entity)) continue;
            WaterElements.ForCellsIn(grid, transform.ValueRO.Position, settings.WaterPoisonRange, ref near);
            foreach (int index in near)
            {
                var cell = cells[index];
                if (!cell.Infected || cell.Frozen > 0f) continue;
                var poison = EffectApply.Refresh(poisoned, entity, settings.PoisonDuration);
                poison.ValueRW.DamagePerSecond = settings.PoisonDamagePerSecond;
                poison.ValueRW.Source = cell.InfectedBy;
                break;
            }
        }
    }

    // One edge of a poisoned cell (to: its neighbour, -1 outside the grid). Clean water may catch it; anything but poisoned
    // water (clean water, shore, ice) is an edge it may clear across, once
    void Edge(DynamicBuffer<WaterCell> cells, int from, int to, float grow, float clear, ref bool cleared, NativeList<int2> spreads, NativeList<int> clears)
    {
        bool water = to >= 0 && cells[to].IsWater && cells[to].Frozen <= 0f;
        if (water && cells[to].Infected) return;     // Inside the poison
        if (water && _random.NextFloat() < grow) spreads.Add(new int2(to, from));
        if (!cleared && _random.NextFloat() < clear)
        {
            clears.Add(from);
            cleared = true;
        }
    }
}

public static class WaterTimers
{
    /// <summary>Counts a cell's chill, ice and flash down (the same on every machine; poison only changes on the host).</summary>
    public static void Tick(ref WaterCell cell, float deltaTime)
    {
        if (cell.ChillTime > 0f)
        {
            cell.ChillTime -= deltaTime;
            if (cell.ChillTime <= 0f) cell.Chill = 0;
        }
        if (cell.Frozen > 0f) cell.Frozen = math.max(0f, cell.Frozen - deltaTime);
        if (cell.Shock > 0f) cell.Shock = math.max(0f, cell.Shock - deltaTime);
    }
}

/// <summary>
/// Every machine: a thin floor collider (Ground layer) on each frozen water cell, a little over the water's surface, so
/// units walk on the ice (and movement skills treat it as floor); removed when it thaws. Each slab reaches Overlap past its
/// cell, so it tucks under the bank (the shore is a curve, the cells are squares: without it a strip of open water, no
/// floor, could part ice and bank) and meets its neighbours; Lift brings its top to just under the bank's ground, so the
/// step on and off is one units walk over (a ground edge higher than about a fifth of a unit's width stops it).
/// On a client also counts chill, ice and flash down (the host's WaterCellSystem does it there).
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
public partial class WaterIceSystem : SystemBase
{
    const float Thickness = 0.3f;
    const float Overlap = 0.5f;     // Meters each slab reaches past its cell on every side
    const float Depth = 0.35f;      // Meters the water's surface is under the bank's ground (the kits' water tiles)
    const float Lift = 0.25f;       // Meters its top is above the water's surface: 0.1 m under the bank
    BlobAssetReference<Collider> _collider;

    protected override void OnCreate()
    {
        RequireForUpdate<WaterGrid>();
        float size = LevelWater.CellSize + 2f * Overlap;
        _collider = BoxCollider.Create(new BoxGeometry { Center = float3.zero, Orientation = quaternion.identity, Size = new float3(size, Thickness, size) },
            new CollisionFilter { BelongsTo = (uint)CollisionLayerHelper.Ground, CollidesWith = ~0u, GroupIndex = 0 });
    }

    protected override void OnDestroy()
    {
        if (_collider.IsCreated) _collider.Dispose();
    }

    protected override void OnUpdate()
    {
        var gridEntity = SystemAPI.GetSingletonEntity<WaterGrid>();
        var grid = SystemAPI.GetComponent<WaterGrid>(gridEntity);
        bool client = !NetSession.IsHost;
        bool hasWorld = SystemAPI.TryGetSingleton<PhysicsWorldSingleton>(out var physics);
        var toCreate = new NativeList<int>(Allocator.Temp);
        var toRemove = new NativeList<Entity>(Allocator.Temp);
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        for (int i = 0; i < cells.Length; i++)
        {
            ref var cell = ref cells.ElementAt(i);
            if (!cell.IsWater) continue;
            if (client) WaterTimers.Tick(ref cell, SystemAPI.Time.DeltaTime);
            if (cell.Frozen > 0f && cell.Ice == Entity.Null) toCreate.Add(i);
            else if (cell.Frozen <= 0f && cell.Ice != Entity.Null)
            {
                toRemove.Add(cell.Ice);
                cell.Ice = Entity.Null;
            }
        }
        if (toRemove.Length > 0) EntityManager.DestroyEntity(toRemove.AsArray());
        if (toCreate.Length == 0) return;

        var waterOnly = new CollisionFilter { BelongsTo = ~0u, CollidesWith = (uint)CollisionLayerHelper.Water, GroupIndex = 0 };
        foreach (int index in toCreate)
        {
            var cell = SystemAPI.GetBuffer<WaterCell>(gridEntity)[index];
            // The water's surface, the first time (its chunk exists by now: something froze it): the ColWaterSurface slab just
            // under the tile's height. A cell on the shore may have none under its middle (its water is in a corner), so it
            // takes a neighbour's in the same body; failing that, Depth under the ground. Never the ground itself: that is the
            // bank's height, and a slab there would stand up out of the water like a wall
            if (float.IsNaN(cell.SurfaceY))
            {
                cell.SurfaceY = cell.GroundY - Depth;
                if (hasWorld)
                {
                    int x = index % grid.Width, z = index / grid.Width;
                    for (int n = 0; n < 9; n++)
                    {
                        int nx = x + Around[n].x, nz = z + Around[n].y;
                        if (nx < 0 || nz < 0 || nx >= grid.Width || nz >= grid.Height) continue;
                        int other = nx + nz * grid.Width;
                        var neighbour = SystemAPI.GetBuffer<WaterCell>(gridEntity)[other];
                        if (neighbour.Body != cell.Body) continue;
                        if (TryFindSurface(physics, grid.CellCenter(other, neighbour.GroundY), waterOnly, out float surface)) { cell.SurfaceY = surface; break; }
                    }
                }
            }
            var position = grid.CellCenter(index, cell.SurfaceY + Lift - Thickness * 0.5f);
            var ice = EntityManager.CreateEntity();
            EntityManager.AddComponentData(ice, LocalTransform.FromPosition(position));
            EntityManager.AddComponentData(ice, new LocalToWorld { Value = float4x4.Translate(position) });
            EntityManager.AddComponentData(ice, new PhysicsCollider { Value = _collider });
            EntityManager.AddSharedComponent(ice, new PhysicsWorldIndex());
            EntityManager.AddComponent<Ground>(ice);
            cell.Ice = ice;
            var written = SystemAPI.GetBuffer<WaterCell>(gridEntity);
            written[index] = cell;
        }
    }

    // The cell itself first, then its neighbours
    static readonly int2[] Around = { new int2(0, 0), new int2(1, 0), new int2(-1, 0), new int2(0, 1), new int2(0, -1),
                                      new int2(1, 1), new int2(-1, 1), new int2(1, -1), new int2(-1, -1) };

    // The ray starts below the top of the ColWaterBlocker (2 m over the tiles), which is on the same layer
    static bool TryFindSurface(in PhysicsWorldSingleton physics, float3 ground, CollisionFilter waterOnly, out float surface)
    {
        var top = ground + new float3(0f, 1f, 0f);
        bool found = physics.CastRay(new RaycastInput { Start = top, End = top - new float3(0f, 4f, 0f), Filter = waterOnly }, out var hit);
        surface = found ? hit.Position.y : 0f;
        return found;
    }
}

/// <summary>
/// The host: a unit left over open water (it thawed under it) with no floor below, that can't walk on water, is moved to
/// the nearest spot with floor around it, so nobody is stuck in water they can't walk out of.
/// </summary>
[UpdateInGroup(typeof(EffectSystemGroup))]
[UpdateAfter(typeof(WaterCellSystem))]
[BurstCompile]
public partial struct WaterRescueSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<WaterGrid>();
        state.RequireForUpdate<PhysicsWorldSingleton>();
        state.RequireForUpdate<MovementConfig>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var gridEntity = SystemAPI.GetSingletonEntity<WaterGrid>();
        var grid = SystemAPI.GetComponent<WaterGrid>(gridEntity);
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
        var config = SystemAPI.GetSingleton<MovementConfig>();
        float minWalkableNormalY = math.cos(math.radians(config.MaxSlope));

        foreach (var (transform, collider, entity) in SystemAPI.Query<RefRW<LocalTransform>, RefRO<PhysicsCollider>>().WithAny<Player, Enemy, Companion>()
                     .WithNone<RigidDeath>().WithEntityAccess())
        {
            int index = grid.CellAt(transform.ValueRO.Position);
            if (index < 0 || !cells[index].IsWater || cells[index].Frozen > 0f) continue;
            if (SystemAPI.HasComponent<WaterWalking>(entity) && SystemAPI.IsComponentEnabled<WaterWalking>(entity)) continue;
            float bottom = UnitMovement.BottomOffset(collider.ValueRO, transform.ValueRO.Rotation, transform.ValueRO.Scale);
            var position = transform.ValueRO.Position;
            if (UnitMovement.TryFindFloor(world, position, bottom, config.StepHeight + 0.5f, config.StepHeight + 0.5f, UnitMovement.GroundLayer, out _)) continue;

            // Rings outward until there's floor the unit fits on
            for (float radius = 1f; radius <= 10f; radius += 1f)
            {
                bool moved = false;
                for (int step = 0; step < 16 && !moved; step++)
                {
                    float angle = step * math.PI * 2f / 16f;
                    var spot = position + new float3(math.cos(angle), 0f, math.sin(angle)) * radius;
                    int spotCell = grid.CellAt(spot);
                    if (spotCell >= 0 && cells[spotCell].IsWater && cells[spotCell].Frozen <= 0f) continue;
                    if (!UnitMovement.TryFindFloor(world, spot, bottom, config.StepHeight + 2f, config.StepHeight + 2f, UnitMovement.GroundLayer, out float floorY)) continue;
                    spot.y = floorY + bottom + UnitMovement.Skin;
                    if (!TeleportSystem.Fits(world, collider.ValueRO, spot, transform.ValueRO.Rotation, transform.ValueRO.Scale, entity, minWalkableNormalY)) continue;
                    transform.ValueRW.Position = spot;
                    moved = true;
                }
                if (moved) break;
            }
        }
    }
}

/// <summary>The host: sends each water cell it changed this frame to the clients.</summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[WorldSystemFilter(GameWorlds.Server)]
public partial class WaterSyncSendSystem : SystemBase
{
    protected override void OnCreate() => RequireForUpdate<WaterGrid>();

    protected override void OnUpdate()
    {
        var gridEntity = SystemAPI.GetSingletonEntity<WaterGrid>();
        var changed = SystemAPI.GetBuffer<WaterChanged>(gridEntity);
        if (changed.Length == 0) return;
        var sent = new NativeHashSet<int>(changed.Length, Allocator.Temp);
        var messages = new NativeList<WaterCellRpc>(Allocator.Temp);
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        foreach (var change in changed)
        {
            if (!sent.Add(change.Cell)) continue;
            var cell = cells[change.Cell];
            messages.Add(new WaterCellRpc { Cell = change.Cell, Frozen = (half)cell.Frozen, Infected = (byte)(cell.Infected ? 1 : 0), Shock = (half)cell.Shock, Chill = (short)cell.Chill });
        }
        changed.Clear();
        foreach (var message in messages) NetPortal.Send(EntityManager, message);
    }
}

/// <summary>A client: the host's changes to water cells (WaterCellRpc).</summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
[UpdateBefore(typeof(WaterIceSystem))]
[WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
public partial class WaterSyncReceiveSystem : SystemBase
{
    EntityQuery _messages, _shocks;

    protected override void OnCreate()
    {
        _messages = SystemAPI.QueryBuilder().WithAll<WaterCellRpc, ReceiveRpcCommandRequest>().Build();
        _shocks = SystemAPI.QueryBuilder().WithAll<WaterShockRpc, ReceiveRpcCommandRequest>().Build();
        RequireAnyForUpdate(_messages, _shocks);
    }

    protected override void OnUpdate()
    {
        using var messages = _messages.ToComponentDataArray<WaterCellRpc>(Allocator.Temp);
        using var shocks = _shocks.ToComponentDataArray<WaterShockRpc>(Allocator.Temp);
        EntityManager.DestroyEntity(_messages);
        EntityManager.DestroyEntity(_shocks);
        if (NetSession.IsHost || !SystemAPI.TryGetSingletonEntity<WaterGrid>(out var gridEntity)) return;
        var cells = SystemAPI.GetBuffer<WaterCell>(gridEntity);
        foreach (var shock in shocks)
            for (int i = 0; i < cells.Length; i++)
                if (cells[i].Body == shock.Body && cells[i].IsWater) cells.ElementAt(i).Shock = LightningSystem.ShockFlash;
        foreach (var message in messages)
        {
            if (message.Cell < 0 || message.Cell >= cells.Length) continue;
            ref var cell = ref cells.ElementAt(message.Cell);
            cell.Frozen = message.Frozen;
            cell.Infected = message.Infected != 0;
            cell.Shock = message.Shock;
            cell.Chill = message.Chill;
            cell.ChillTime = cell.Chill > 0 ? 1f : 0f;   // Only shown on a client; the host decides when it freezes
        }
    }
}
