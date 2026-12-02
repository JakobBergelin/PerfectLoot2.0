using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>
/// The players' side for skills cast on allies (Lifeline, Stasis): players and their companions that are alive. The
/// caster counts too, so such a skill always has a target.
/// </summary>
public static class Allies
{
    public static EntityQuery Query(ref SystemState state) =>
        new EntityQueryBuilder(Allocator.Temp).WithAll<LocalTransform, Health>().WithAny<Player, Companion>().WithNone<RigidDeath>().Build(ref state);

    /// <summary>The living ally nearest aim (on the ground plane) within range of the caster; the caster when none is.</summary>
    public static Entity NearestTo(float3 aim, Entity caster, float3 casterPosition, float range,
                                   NativeArray<Entity> entities, NativeArray<LocalTransform> transforms, NativeArray<Health> healths)
    {
        var best = caster;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < entities.Length; i++)
        {
            if (healths[i].CurrentValue <= 0f) continue;
            var position = transforms[i].Position;
            if (math.distancesq(position.xz, casterPosition.xz) > range * range && entities[i] != caster) continue;
            float distance = math.distancesq(position.xz, aim.xz);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = entities[i];
            }
        }
        return best;
    }
}
