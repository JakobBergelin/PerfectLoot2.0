using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Steadfast: debuffs on the wearer (chill, freeze, poison, each bleed and burn) count down faster, so they end
/// DebuffReduction sooner: 20% shorter is 25% faster. Before TimedEffectSystem (OrderLast), which ticks them and ends the ones at 0.
/// </summary>
[UpdateInGroup(typeof(EffectSystemGroup))]
[BurstCompile]
public partial struct SteadfastSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<Steadfast>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        state.CompleteDependency();  // Effects are ticked in jobs (TimedEffectSystem)
        float deltaTime = SystemAPI.Time.DeltaTime;
        foreach (var (steadfast, entity) in SystemAPI.Query<RefRO<Steadfast>>().WithEntityAccess())
        {
            float reduction = math.clamp(steadfast.ValueRO.DebuffReduction, 0f, 0.9f);
            float extra = deltaTime * reduction / (1f - reduction);

            if (SystemAPI.HasComponent<Chilled>(entity) && SystemAPI.IsComponentEnabled<Chilled>(entity))
                SystemAPI.GetComponentRW<Chilled>(entity).ValueRW.TimeRemaining -= extra;
            if (SystemAPI.HasComponent<Frozen>(entity) && SystemAPI.IsComponentEnabled<Frozen>(entity))
                SystemAPI.GetComponentRW<Frozen>(entity).ValueRW.TimeRemaining -= extra;
            if (SystemAPI.HasComponent<Poisoned>(entity) && SystemAPI.IsComponentEnabled<Poisoned>(entity))
                SystemAPI.GetComponentRW<Poisoned>(entity).ValueRW.TimeRemaining -= extra;
            // Bleeds and burns are ended by EffectDamageSystem once at 0
            if (SystemAPI.HasBuffer<BleedInstance>(entity))
            {
                var bleeds = SystemAPI.GetBuffer<BleedInstance>(entity);
                for (int i = 0; i < bleeds.Length; i++) bleeds.ElementAt(i).TimeRemaining -= extra;
            }
            if (SystemAPI.HasBuffer<BurnInstance>(entity))
            {
                var burns = SystemAPI.GetBuffer<BurnInstance>(entity);
                for (int i = 0; i < burns.Length; i++) burns.ElementAt(i).TimeRemaining -= extra;
            }
        }
    }
}

/// <summary>
/// Inner Fire: a Frozen wearer thaws at once when its timer is at 0, and the timer starts over at Cooldown. After
/// ChillSystem, so a freeze breaks the frame it starts.
/// </summary>
[UpdateInGroup(typeof(EffectSystemGroup))]
[UpdateAfter(typeof(ChillSystem))]
[UpdateBefore(typeof(EffectMovementSystem))]
[BurstCompile]
public partial struct InnerFireSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<InnerFire>();

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        state.CompleteDependency();  // Effects are ticked in jobs (TimedEffectSystem)
        float deltaTime = SystemAPI.Time.DeltaTime;
        foreach (var (innerFire, entity) in SystemAPI.Query<RefRW<InnerFire>>().WithEntityAccess())
        {
            ref var fire = ref innerFire.ValueRW;
            fire.Remaining = math.max(0f, fire.Remaining - deltaTime);
            if (fire.Remaining > 0f || !SystemAPI.HasComponent<Frozen>(entity) || !SystemAPI.IsComponentEnabled<Frozen>(entity)) continue;
            SystemAPI.SetComponentEnabled<Frozen>(entity, false);
            fire.Remaining = fire.Cooldown;
        }
    }
}
