using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<BrokenPromisesBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Invulnerable>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<ShadowstepBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Poisoned>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Chilled>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Frozen>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Conductive>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Sundered>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<BloodrushBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<PrismBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<PoisonMark>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<AfterglowBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<ThrallMark>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Exposed>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<FrostLanceBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<BloodRiteBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<Risen>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<ChargeBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<BearFormBuff>))]
[assembly: RegisterGenericJobType(typeof(TickTimedEffectJob<LightbringerBuff>))]

/// <summary>Counts a timed effect down on every unit that has it enabled, and disables it when it runs out.</summary>
[BurstCompile]
public struct TickTimedEffectJob<T> : IJobChunk where T : unmanaged, IComponentData, IEnableableComponent, ITimedEffect
{
    public ComponentTypeHandle<T> Handle;
    public float DeltaTime;

    public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
    {
        var effects = chunk.GetNativeArray(ref Handle);
        var enumerator = new ChunkEntityEnumerator(useEnabledMask, chunkEnabledMask, chunk.Count);
        while (enumerator.NextEntityIndex(out int i))
        {
            var effect = effects[i];
            effect.TimeRemaining -= DeltaTime;
            effects[i] = effect;
            if (effect.TimeRemaining <= 0f) chunk.SetComponentEnabled(ref Handle, i, false);
        }
    }
}

/// <summary>Counts down every timed effect (in parallel; only units that have the effect are visited).</summary>
[UpdateInGroup(typeof(EffectSystemGroup), OrderLast = true)]
[BurstCompile]
public partial struct TimedEffectSystem : ISystem
{
    EntityQuery _brokenPromises, _invulnerable, _shadowstep, _poisoned, _chilled, _frozen, _conductive, _sundered, _bloodrush, _prism, _poisonMark, _afterglow, _thrallMark, _frostLance, _bloodRite, _risen, _charge, _bearForm, _lightbringer, _exposed;
    ComponentTypeHandle<BrokenPromisesBuff> _brokenPromisesHandle;
    ComponentTypeHandle<Invulnerable> _invulnerableHandle;
    ComponentTypeHandle<ShadowstepBuff> _shadowstepHandle;
    ComponentTypeHandle<Poisoned> _poisonedHandle;
    ComponentTypeHandle<Chilled> _chilledHandle;
    ComponentTypeHandle<Frozen> _frozenHandle;
    ComponentTypeHandle<Conductive> _conductiveHandle;
    ComponentTypeHandle<Sundered> _sunderedHandle;
    ComponentTypeHandle<BloodrushBuff> _bloodrushHandle;
    ComponentTypeHandle<PrismBuff> _prismHandle;
    ComponentTypeHandle<PoisonMark> _poisonMarkHandle;
    ComponentTypeHandle<AfterglowBuff> _afterglowHandle;
    ComponentTypeHandle<FrostLanceBuff> _frostLanceHandle;
    ComponentTypeHandle<BloodRiteBuff> _bloodRiteHandle;
    ComponentTypeHandle<Risen> _risenHandle;
    ComponentTypeHandle<ChargeBuff> _chargeHandle;
    ComponentTypeHandle<BearFormBuff> _bearFormHandle;
    ComponentTypeHandle<LightbringerBuff> _lightbringerHandle;
    ComponentTypeHandle<ThrallMark> _thrallMarkHandle;
    ComponentTypeHandle<Exposed> _exposedHandle;

    public void OnCreate(ref SystemState state)
    {
        _brokenPromises = SystemAPI.QueryBuilder().WithAllRW<BrokenPromisesBuff>().Build();
        _invulnerable = SystemAPI.QueryBuilder().WithAllRW<Invulnerable>().Build();
        _shadowstep = SystemAPI.QueryBuilder().WithAllRW<ShadowstepBuff>().Build();
        _poisoned = SystemAPI.QueryBuilder().WithAllRW<Poisoned>().Build();
        _chilled = SystemAPI.QueryBuilder().WithAllRW<Chilled>().Build();
        _frozen = SystemAPI.QueryBuilder().WithAllRW<Frozen>().Build();
        _conductive = SystemAPI.QueryBuilder().WithAllRW<Conductive>().Build();
        _sundered = SystemAPI.QueryBuilder().WithAllRW<Sundered>().Build();
        _bloodrush = SystemAPI.QueryBuilder().WithAllRW<BloodrushBuff>().Build();
        _prism = SystemAPI.QueryBuilder().WithAllRW<PrismBuff>().Build();
        _poisonMark = SystemAPI.QueryBuilder().WithAllRW<PoisonMark>().Build();
        _afterglow = SystemAPI.QueryBuilder().WithAllRW<AfterglowBuff>().Build();
        _frostLance = SystemAPI.QueryBuilder().WithAllRW<FrostLanceBuff>().Build();
        _bloodRite = SystemAPI.QueryBuilder().WithAllRW<BloodRiteBuff>().Build();
        _risen = SystemAPI.QueryBuilder().WithAllRW<Risen>().Build();
        _charge = SystemAPI.QueryBuilder().WithAllRW<ChargeBuff>().Build();
        _bearForm = SystemAPI.QueryBuilder().WithAllRW<BearFormBuff>().Build();
        _lightbringer = SystemAPI.QueryBuilder().WithAllRW<LightbringerBuff>().Build();
        _thrallMark = SystemAPI.QueryBuilder().WithAllRW<ThrallMark>().Build();
        _exposed = SystemAPI.QueryBuilder().WithAllRW<Exposed>().Build();
        _brokenPromisesHandle = state.GetComponentTypeHandle<BrokenPromisesBuff>();
        _invulnerableHandle = state.GetComponentTypeHandle<Invulnerable>();
        _shadowstepHandle = state.GetComponentTypeHandle<ShadowstepBuff>();
        _poisonedHandle = state.GetComponentTypeHandle<Poisoned>();
        _chilledHandle = state.GetComponentTypeHandle<Chilled>();
        _frozenHandle = state.GetComponentTypeHandle<Frozen>();
        _conductiveHandle = state.GetComponentTypeHandle<Conductive>();
        _sunderedHandle = state.GetComponentTypeHandle<Sundered>();
        _bloodrushHandle = state.GetComponentTypeHandle<BloodrushBuff>();
        _prismHandle = state.GetComponentTypeHandle<PrismBuff>();
        _poisonMarkHandle = state.GetComponentTypeHandle<PoisonMark>();
        _afterglowHandle = state.GetComponentTypeHandle<AfterglowBuff>();
        _frostLanceHandle = state.GetComponentTypeHandle<FrostLanceBuff>();
        _bloodRiteHandle = state.GetComponentTypeHandle<BloodRiteBuff>();
        _risenHandle = state.GetComponentTypeHandle<Risen>();
        _chargeHandle = state.GetComponentTypeHandle<ChargeBuff>();
        _bearFormHandle = state.GetComponentTypeHandle<BearFormBuff>();
        _lightbringerHandle = state.GetComponentTypeHandle<LightbringerBuff>();
        _thrallMarkHandle = state.GetComponentTypeHandle<ThrallMark>();
        _exposedHandle = state.GetComponentTypeHandle<Exposed>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        _brokenPromisesHandle.Update(ref state);
        _invulnerableHandle.Update(ref state);
        _shadowstepHandle.Update(ref state);
        _poisonedHandle.Update(ref state);
        _chilledHandle.Update(ref state);
        _frozenHandle.Update(ref state);
        _conductiveHandle.Update(ref state);
        _sunderedHandle.Update(ref state);
        _bloodrushHandle.Update(ref state);
        _prismHandle.Update(ref state);
        _poisonMarkHandle.Update(ref state);
        _afterglowHandle.Update(ref state);
        _frostLanceHandle.Update(ref state);
        _bloodRiteHandle.Update(ref state);
        _risenHandle.Update(ref state);
        _chargeHandle.Update(ref state);
        _bearFormHandle.Update(ref state);
        _lightbringerHandle.Update(ref state);
        _thrallMarkHandle.Update(ref state);
        _exposedHandle.Update(ref state);

        // One line per timed effect
        var dependency = state.Dependency;
        var a = new TickTimedEffectJob<BrokenPromisesBuff> { Handle = _brokenPromisesHandle, DeltaTime = deltaTime }.ScheduleParallel(_brokenPromises, dependency);
        var b = new TickTimedEffectJob<Invulnerable> { Handle = _invulnerableHandle, DeltaTime = deltaTime }.ScheduleParallel(_invulnerable, dependency);
        var c = new TickTimedEffectJob<Poisoned> { Handle = _poisonedHandle, DeltaTime = deltaTime }.ScheduleParallel(_poisoned, dependency);
        var d = new TickTimedEffectJob<Chilled> { Handle = _chilledHandle, DeltaTime = deltaTime }.ScheduleParallel(_chilled, dependency);
        var e = new TickTimedEffectJob<Frozen> { Handle = _frozenHandle, DeltaTime = deltaTime }.ScheduleParallel(_frozen, dependency);
        var f = new TickTimedEffectJob<ShadowstepBuff> { Handle = _shadowstepHandle, DeltaTime = deltaTime }.ScheduleParallel(_shadowstep, dependency);
        var g = new TickTimedEffectJob<Conductive> { Handle = _conductiveHandle, DeltaTime = deltaTime }.ScheduleParallel(_conductive, dependency);
        var h = new TickTimedEffectJob<Sundered> { Handle = _sunderedHandle, DeltaTime = deltaTime }.ScheduleParallel(_sundered, dependency);
        var i = new TickTimedEffectJob<BloodrushBuff> { Handle = _bloodrushHandle, DeltaTime = deltaTime }.ScheduleParallel(_bloodrush, dependency);
        var j = new TickTimedEffectJob<PrismBuff> { Handle = _prismHandle, DeltaTime = deltaTime }.ScheduleParallel(_prism, dependency);
        var k = new TickTimedEffectJob<PoisonMark> { Handle = _poisonMarkHandle, DeltaTime = deltaTime }.ScheduleParallel(_poisonMark, dependency);
        var l = new TickTimedEffectJob<AfterglowBuff> { Handle = _afterglowHandle, DeltaTime = deltaTime }.ScheduleParallel(_afterglow, dependency);
        var m = new TickTimedEffectJob<ThrallMark> { Handle = _thrallMarkHandle, DeltaTime = deltaTime }.ScheduleParallel(_thrallMark, dependency);
        var n = new TickTimedEffectJob<FrostLanceBuff> { Handle = _frostLanceHandle, DeltaTime = deltaTime }.ScheduleParallel(_frostLance, dependency);
        var o = new TickTimedEffectJob<BloodRiteBuff> { Handle = _bloodRiteHandle, DeltaTime = deltaTime }.ScheduleParallel(_bloodRite, dependency);
        var p = new TickTimedEffectJob<Risen> { Handle = _risenHandle, DeltaTime = deltaTime }.ScheduleParallel(_risen, dependency);
        var q = new TickTimedEffectJob<ChargeBuff> { Handle = _chargeHandle, DeltaTime = deltaTime }.ScheduleParallel(_charge, dependency);
        var r = new TickTimedEffectJob<BearFormBuff> { Handle = _bearFormHandle, DeltaTime = deltaTime }.ScheduleParallel(_bearForm, dependency);
        var s = new TickTimedEffectJob<LightbringerBuff> { Handle = _lightbringerHandle, DeltaTime = deltaTime }.ScheduleParallel(_lightbringer, dependency);
        var t = new TickTimedEffectJob<Exposed> { Handle = _exposedHandle, DeltaTime = deltaTime }.ScheduleParallel(_exposed, dependency);
        state.Dependency = JobHandle.CombineDependencies(JobHandle.CombineDependencies(a, b, c), JobHandle.CombineDependencies(d, e, f), JobHandle.CombineDependencies(JobHandle.CombineDependencies(g, h, k), JobHandle.CombineDependencies(JobHandle.CombineDependencies(i, j, l), JobHandle.CombineDependencies(JobHandle.CombineDependencies(m, n, o), JobHandle.CombineDependencies(p, q), JobHandle.CombineDependencies(r, s, t)))));
    }
}

/// <summary>
/// A unit chilled to the maximum stacks freezes: Chilled is disabled and Frozen applied. A freeze by a Deep Freeze
/// wearer's chill (Chilled.Source) lasts its ExtraSeconds longer.
/// </summary>
[UpdateInGroup(typeof(EffectSystemGroup))]
[BurstCompile]
public partial struct ChillSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<StatusEffectConfig>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var settings = SystemAPI.GetSingleton<StatusEffectConfig>();
        var frozenLookup = SystemAPI.GetComponentLookup<Frozen>();
        var deepFreezes = SystemAPI.GetComponentLookup<DeepFreeze>(true);
        foreach (var (chilled, entity) in SystemAPI.Query<RefRO<Chilled>>().WithEntityAccess())
        {
            if (chilled.ValueRO.Stacks < settings.ChillMaxStacks) continue;
            SystemAPI.SetComponentEnabled<Chilled>(entity, false);
            var source = chilled.ValueRO.Source;
            float duration = settings.FrozenDuration + (deepFreezes.HasComponent(source) ? deepFreezes[source].ExtraSeconds : 0f);
            if (frozenLookup.HasComponent(entity)) EffectApply.Refresh(frozenLookup, entity, duration);
        }
    }
}

/// <summary>Poisoned: lowers the finished health regeneration, after all bonuses. Negative regeneration is left as it is.</summary>
[UpdateInGroup(typeof(FinalizeStatsSystemGroup))]
[UpdateAfter(typeof(FinalizeStatsSystem))]
[BurstCompile]
public partial struct PoisonedRegenerationSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<StatusEffectConfig>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float kept = 1f - SystemAPI.GetSingleton<StatusEffectConfig>().PoisonHealthRegenerationReduction;
        foreach (var regeneration in SystemAPI.Query<RefRW<HealthRegeneration>>().WithAll<Poisoned>())
            if (regeneration.ValueRO.Value > 0f) regeneration.ValueRW.Value *= kept;
    }
}

/// <summary>
/// Damage over time, dealt as sub-damage: Bleeding (a fraction of current health per second, per bleed), Burning and
/// Poisoned (damage per second). Also adds it up for the combat text (EffectDamageTextSystem).
/// </summary>
[UpdateInGroup(typeof(EffectSystemGroup))]
[BurstCompile]
public partial struct EffectDamageSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<StatusEffectConfig>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var settings = SystemAPI.GetSingleton<StatusEffectConfig>();
        float deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (bleeds, health, damage, text, entity) in SystemAPI.Query<DynamicBuffer<BleedInstance>, RefRO<Health>, DynamicBuffer<DamageInstance>, RefRW<EffectDamageText>>().WithAll<Bleeding>().WithEntityAccess())
        {
            for (int i = bleeds.Length - 1; i >= 0; i--)
            {
                float amount = health.ValueRO.CurrentValue * settings.BleedDamageHealthMultiplier * deltaTime;
                damage.Add(new DamageInstance { Damage = amount, Type = DamageType.Physical, Hierarchy = DamageHierarchy.Sub, Origin = DamageLabel.Bleed, Source = bleeds[i].Source });
                text.ValueRW.Bleed += amount;

                ref var bleed = ref bleeds.ElementAt(i);
                bleed.TimeRemaining -= deltaTime;
                if (bleed.TimeRemaining <= 0f) bleeds.RemoveAt(i);
            }
            if (bleeds.IsEmpty) SystemAPI.SetComponentEnabled<Bleeding>(entity, false);
        }

        foreach (var (burns, damage, text, entity) in SystemAPI.Query<DynamicBuffer<BurnInstance>, DynamicBuffer<DamageInstance>, RefRW<EffectDamageText>>().WithAll<Burning>().WithEntityAccess())
        {
            for (int i = burns.Length - 1; i >= 0; i--)
            {
                float amount = burns[i].DamagePerSecond * deltaTime;
                damage.Add(new DamageInstance { Damage = amount, Type = DamageType.Fire, Hierarchy = DamageHierarchy.Sub, Origin = DamageLabel.Burn, Source = burns[i].Source });
                text.ValueRW.Burn += amount;

                ref var burn = ref burns.ElementAt(i);
                burn.TimeRemaining -= deltaTime;
                if (burn.TimeRemaining <= 0f) burns.RemoveAt(i);
            }
            if (burns.IsEmpty) SystemAPI.SetComponentEnabled<Burning>(entity, false);
        }

        // Poisoned's timer is counted down by TimedEffectSystem
        foreach (var (poisoned, damage, text) in SystemAPI.Query<RefRO<Poisoned>, DynamicBuffer<DamageInstance>, RefRW<EffectDamageText>>())
        {
            float amount = poisoned.ValueRO.DamagePerSecond * deltaTime;
            damage.Add(new DamageInstance { Damage = amount, Type = DamageType.Poison, Hierarchy = DamageHierarchy.Sub, Origin = DamageLabel.Poison, Source = poisoned.ValueRO.Source });
            text.ValueRW.Poison += amount;
        }
    }
}

/// <summary>Works out how Chilled (slow per stack) and Frozen or rising (no actions) limit each unit's movement and skills.</summary>
[UpdateInGroup(typeof(EffectSystemGroup))]
[BurstCompile]
public partial struct EffectMovementSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<StatusEffectConfig>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float slowPerStack = SystemAPI.GetSingleton<StatusEffectConfig>().ChillSlowPerStack;
        var rising = SystemAPI.GetComponentLookup<SpawnRise>(true);
        foreach (var (modifiers, chilled, chilledEnabled, frozenEnabled, entity) in SystemAPI
                     .Query<RefRW<MovementModifiers>, RefRO<Chilled>, EnabledRefRO<Chilled>, EnabledRefRO<Frozen>>()
                     .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
        {
            float speed = chilledEnabled.ValueRO ? 1f - chilled.ValueRO.Stacks * slowPerStack : 1f;
            modifiers.ValueRW.SpeedMultiplier = math.saturate(speed);
            // Rising out of the ground (raised by Raise Dead, or spawning) acts like being frozen
            modifiers.ValueRW.PreventsActions = frozenEnabled.ValueRO || rising.HasComponent(entity);
        }
    }
}

/// <summary>Adds the Broken Promises buff's critical chance while it is active.</summary>
[UpdateInGroup(typeof(FlatStatsSystemGroup))]
[BurstCompile]
public partial struct BrokenPromisesBuffStatsSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (buff, stats) in SystemAPI.Query<RefRO<BrokenPromisesBuff>, RefRW<CalculatedStats>>())
            stats.ValueRW.Value.CriticalChance += buff.ValueRO.CriticalChanceBonus;
    }
}

/// <summary>
/// Rebuilds the player's (and a boss's) EffectDisplay list from its enabled effect components, for the HUD, and its HoveredEffect list
/// from those of the unit it has the mouse over, for the unit panel. One block per effect. On the host, where the effects
/// are: a remote player's EffectDisplay is sent to its owner.
/// </summary>
[UpdateInGroup(typeof(FeedbackSystemGroup))]
[WorldSystemFilter(GameWorlds.Server)]
[BurstCompile]
public partial struct EffectDisplaySystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<StatusEffectConfig>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float slowPerStack = SystemAPI.GetSingleton<StatusEffectConfig>().ChillSlowPerStack;
        foreach (var (display, entity) in SystemAPI.Query<DynamicBuffer<EffectDisplay>>().WithEntityAccess())
            Fill(ref state, display, entity, slowPerStack);

        foreach (var (hovered, inputs) in SystemAPI.Query<DynamicBuffer<HoveredEffect>, RefRO<InputsData>>())
        {
            var display = hovered.Reinterpret<EffectDisplay>();
            display.Clear();
            if (state.EntityManager.Exists(inputs.ValueRO.Hovered)) Fill(ref state, display, inputs.ValueRO.Hovered, slowPerStack);
        }
    }

    void Fill(ref SystemState state, DynamicBuffer<EffectDisplay> display, Entity entity, float slowPerStack)
    {
        display.Clear();

        if (IsActive<BrokenPromisesBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<BrokenPromisesBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.BrokenPromises, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.CriticalChanceBonus });
        }
        if (IsActive<DeathsDoorBuff>(ref state, entity))
            display.Add(new EffectDisplay { Type = EffectType.DeathsDoor, Stacks = 1, Magnitude = SystemAPI.GetComponent<DeathsDoorBuff>(entity).CriticalChanceBonus });
        if (IsActive<CounterStrikeCharge>(ref state, entity))
            display.Add(new EffectDisplay { Type = EffectType.CounterStrike, Stacks = SystemAPI.GetComponent<CounterStrikeCharge>(entity).Stacks });
        if (IsActive<BloodrushBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<BloodrushBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Bloodrush, Stacks = buff.Stacks, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.Stacks * buff.AttackSpeedPerStack });
        }
        if (IsActive<PrismBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<PrismBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Prism, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.DamageBonus });
        }
        if (IsActive<AnchorBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<AnchorBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Anchor, Stacks = buff.Stacks, Magnitude = buff.Stacks * buff.ArmorPerStack });
        }
        if (IsActive<MomentumBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<MomentumBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Momentum, Stacks = buff.Stacks, Magnitude = buff.Stacks * buff.DamagePerStack });
        }
        if (IsActive<AsceticBuff>(ref state, entity))
            display.Add(new EffectDisplay { Type = EffectType.Ascetic, Stacks = 1, Magnitude = SystemAPI.GetComponent<AsceticBuff>(entity).DamageBonus });
        if (IsActive<AfterglowBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<AfterglowBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Afterglow, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.DamageBonus });
        }
        if (IsActive<PackInstinctBuff>(ref state, entity))
            display.Add(new EffectDisplay { Type = EffectType.PackInstinct, Stacks = 1, Magnitude = SystemAPI.GetComponent<PackInstinctBuff>(entity).CriticalChanceBonus });
        // Only for units with out-of-combat regeneration (from items)
        if (SystemAPI.HasComponent<CombatTimer>(entity) && SystemAPI.GetComponent<CombatTimer>(entity).IsOutOfCombat(SystemAPI.Time.ElapsedTime))
        {
            var stats = SystemAPI.GetComponent<CalculatedStats>(entity).Value;
            if (stats.OutOfCombatHealthRegeneration > 0f || stats.OutOfCombatResourceRegeneration > 0f)
                display.Add(new EffectDisplay { Type = EffectType.OutOfCombat, Stacks = 1 });
        }
        if (IsActive<LifeLinkBuff>(ref state, entity))
            display.Add(new EffectDisplay { Type = EffectType.LifeLink, Stacks = 1, Magnitude = SystemAPI.GetComponent<LifeLinkBuff>(entity).HealthRegeneration });
        var aura = SystemAPI.GetComponent<ResistanceAuraBuff>(entity);
        if (aura.ColdStacks > 0)
            display.Add(new EffectDisplay { Type = EffectType.BoneWard, Stacks = aura.ColdStacks, Magnitude = aura.ColdResistance });
        if (aura.PoisonStacks > 0)
            display.Add(new EffectDisplay { Type = EffectType.FesteringHorde, Stacks = aura.PoisonStacks, Magnitude = aura.PoisonResistance });
        if (IsActive<Refraction>(ref state, entity))
            display.Add(new EffectDisplay { Type = EffectType.Refraction, Stacks = SystemAPI.GetComponent<Refraction>(entity).Stacks });
        if (IsActive<Invulnerable>(ref state, entity))
        {
            var invulnerable = SystemAPI.GetComponent<Invulnerable>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Invulnerable, Stacks = 1, TimeRemaining = invulnerable.TimeRemaining, Duration = invulnerable.Duration });
        }
        if (IsActive<ShadowstepBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<ShadowstepBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Shadowstep, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.AttackSpeedBonus });
        }
        if (IsActive<ChargeBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<ChargeBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Charge, Stacks = buff.AttacksLeft, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.AttackSpeedBonus });
        }
        if (IsActive<FrostLanceBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<FrostLanceBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.FrostLance, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.ProjectileDamageReduction });
        }
        if (IsActive<BloodRiteBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<BloodRiteBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.BloodRite, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.Strength });
        }
        if (IsActive<BearFormBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<BearFormBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.BearForm, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.Health });
        }
        if (IsActive<StasisBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<StasisBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Stasis, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration, Magnitude = buff.Pending });
        }
        if (IsActive<LightbringerBuff>(ref state, entity))
        {
            var buff = SystemAPI.GetComponent<LightbringerBuff>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Lightbringer, Stacks = 1, TimeRemaining = buff.TimeRemaining, Duration = buff.Duration });
        }
        if (IsActive<Risen>(ref state, entity))
        {
            var risen = SystemAPI.GetComponent<Risen>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Risen, Stacks = 1, TimeRemaining = risen.TimeRemaining, Duration = risen.Duration });
        }
        if (IsActive<Bleeding>(ref state, entity) && SystemAPI.HasBuffer<BleedInstance>(entity))
        {
            var bleeds = SystemAPI.GetBuffer<BleedInstance>(entity);
            var entry = new EffectDisplay { Type = EffectType.Bleeding, Stacks = bleeds.Length };
            foreach (var bleed in bleeds)
                if (bleed.TimeRemaining > entry.TimeRemaining) { entry.TimeRemaining = bleed.TimeRemaining; entry.Duration = bleed.Duration; }
            display.Add(entry);
        }
        if (IsActive<Burning>(ref state, entity) && SystemAPI.HasBuffer<BurnInstance>(entity))
        {
            var burns = SystemAPI.GetBuffer<BurnInstance>(entity);
            var entry = new EffectDisplay { Type = EffectType.Burning, Stacks = burns.Length };
            foreach (var burn in burns)
            {
                entry.Magnitude += burn.DamagePerSecond;
                if (burn.TimeRemaining > entry.TimeRemaining) { entry.TimeRemaining = burn.TimeRemaining; entry.Duration = burn.Duration; }
            }
            display.Add(entry);
        }
        if (SystemAPI.HasBuffer<StolenPassive>(entity) && !SystemAPI.GetBuffer<StolenPassive>(entity).IsEmpty)
        {
            var entry = new EffectDisplay { Type = EffectType.StolenSouls };
            foreach (var stolen in SystemAPI.GetBuffer<StolenPassive>(entity))
            {
                entry.Stacks++;
                if (stolen.TimeRemaining > entry.TimeRemaining) { entry.TimeRemaining = stolen.TimeRemaining; entry.Duration = stolen.Duration; }
            }
            display.Add(entry);
        }
        if (SystemAPI.HasBuffer<DelayedDamage>(entity) && !SystemAPI.GetBuffer<DelayedDamage>(entity).IsEmpty)
        {
            var entry = new EffectDisplay { Type = EffectType.DelayedDamage, Stacks = 1 };
            foreach (var delayed in SystemAPI.GetBuffer<DelayedDamage>(entity))
            {
                entry.Magnitude += delayed.DamagePerSecond;
                if (delayed.TimeRemaining > entry.TimeRemaining) { entry.TimeRemaining = delayed.TimeRemaining; entry.Duration = delayed.Duration; }
            }
            display.Add(entry);
        }
        if (IsActive<Poisoned>(ref state, entity))
        {
            var poisoned = SystemAPI.GetComponent<Poisoned>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Poisoned, Stacks = 1, TimeRemaining = poisoned.TimeRemaining, Duration = poisoned.Duration, Magnitude = poisoned.DamagePerSecond });
        }
        if (IsActive<ThrallMark>(ref state, entity))
        {
            var mark = SystemAPI.GetComponent<ThrallMark>(entity);
            display.Add(new EffectDisplay { Type = EffectType.ThrallMark, Stacks = 1, TimeRemaining = mark.TimeRemaining, Duration = mark.Duration });
        }
        if (IsActive<Exposed>(ref state, entity))
        {
            var exposed = SystemAPI.GetComponent<Exposed>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Exposed, Stacks = 1, TimeRemaining = exposed.TimeRemaining, Duration = exposed.Duration, Magnitude = exposed.CriticalChanceBonus });
        }
        if (IsActive<Chilled>(ref state, entity))
        {
            var chilled = SystemAPI.GetComponent<Chilled>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Chilled, Stacks = chilled.Stacks, TimeRemaining = chilled.TimeRemaining, Duration = chilled.Duration, Magnitude = math.saturate(chilled.Stacks * slowPerStack) });
        }
        if (IsActive<Frozen>(ref state, entity))
        {
            var frozen = SystemAPI.GetComponent<Frozen>(entity);
            display.Add(new EffectDisplay { Type = EffectType.Frozen, Stacks = 1, TimeRemaining = frozen.TimeRemaining, Duration = frozen.Duration });
        }
    }

    static bool IsActive<T>(ref SystemState state, Entity entity) where T : unmanaged, IComponentData, IEnableableComponent
        => state.EntityManager.HasComponent<T>(entity) && state.EntityManager.IsComponentEnabled<T>(entity);
}
