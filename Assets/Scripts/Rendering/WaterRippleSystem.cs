using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// Ripples on the water where swimmers (Swimmer) are: a ring is dropped under each one every DropDistance it swims, so a
/// moving swimmer leaves a trail, and every IdleInterval while it sits still (a softer one). The newest MaxRipples go to
/// PL_Liquid.shader as global values, which draws each as a ring that grows and fades. Every machine runs it from the
/// swimmers it shows, so everyone sees the same water.
/// </summary>
[WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
[UpdateInGroup(typeof(PresentationSystemGroup))]
public partial struct WaterRippleSystem : ISystem, ISystemStartStop
{
    const int MaxRipples = 32;          // PL_MAX_RIPPLES in PL_Liquid.shader
    const float DropDistance = 0.6f;    // Meters swum between rings
    const float IdleInterval = 1.2f;    // Seconds between rings while it sits still

    static readonly int RipplesId = Shader.PropertyToID("_PL_Ripples"), CountId = Shader.PropertyToID("_PL_RippleCount");
    // xz: where, z: when (shader time), w: strength (1 swimming, 0.5 sitting still)
    static readonly Vector4[] Ripples = new Vector4[MaxRipples];
    static int _next, _count;

    // Per swimmer: where and when its last ring was dropped (xy position, z time)
    NativeHashMap<Entity, float3> _lastDrop;

    public void OnCreate(ref SystemState state) => _lastDrop = new NativeHashMap<Entity, float3>(16, Allocator.Persistent);

    public void OnUpdate(ref SystemState state)
    {
        // The shader's _Time.y
        float now = Time.timeSinceLevelLoad;
        foreach (var (transform, entity) in SystemAPI.Query<RefRO<LocalToWorld>>().WithAll<Swimmer>().WithEntityAccess())
        {
            var at = transform.ValueRO.Position.xz;
            if (!_lastDrop.TryGetValue(entity, out var last) || now < last.z)
            {
                Drop(at, now, 1f);
                _lastDrop[entity] = new float3(at, now);
                continue;
            }
            if (math.distance(at, last.xy) >= DropDistance) Drop(at, now, 1f);
            else if (now - last.z >= IdleInterval) Drop(at, now, 0.5f);
            else continue;
            _lastDrop[entity] = new float3(at, now);
        }
        // Forget swimmers that are gone
        using var known = _lastDrop.GetKeyArray(Allocator.Temp);
        foreach (var entity in known)
            if (!state.EntityManager.Exists(entity)) _lastDrop.Remove(entity);

        Shader.SetGlobalVectorArray(RipplesId, Ripples);
        Shader.SetGlobalInt(CountId, _count);
    }

    static void Drop(float2 at, float time, float strength)
    {
        Ripples[_next] = new Vector4(at.x, at.y, time, strength);
        _next = (_next + 1) % MaxRipples;
        _count = math.min(_count + 1, MaxRipples);
    }

    // Global shader values outlive the world: no ripples once it's gone
    public void OnStartRunning(ref SystemState state) { }
    public void OnStopRunning(ref SystemState state) => Clear();

    public void OnDestroy(ref SystemState state)
    {
        Clear();
        if (_lastDrop.IsCreated) _lastDrop.Dispose();
    }

    static void Clear()
    {
        _next = _count = 0;
        Shader.SetGlobalInt(CountId, 0);
    }
}
