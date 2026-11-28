using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace LevelGeneration
{
    /// <summary>
    /// Puts units on the ground: a thin sphere cast straight down against the Ground layer finds the floor, and the unit
    /// is placed so the lowest point of its collider is just above it. A unit whose feet start inside the floor can't
    /// find the floor to follow (UnitMoverSystem only looks StepHeight above its feet), so it would be stuck.
    /// </summary>
    public static class GroundPlacement
    {
        /// <summary>Gap between the collider's lowest point and the ground.</summary>
        public const float Skin = 0.05f;
        const float RayStartHeight = 20f;
        const float RayLength = 60f;
        // A plain ray can slip through the seam between two floor pieces (cell centers are often exactly on one)
        const float ProbeRadius = 0.1f;

        /// <summary>The current physics world (completes the jobs writing it), or false before physics has run.</summary>
        public static bool TryGetCollisionWorld(EntityManager entityManager, out CollisionWorld collisionWorld)
        {
            collisionWorld = default;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<PhysicsWorldSingleton>());
            if (query.IsEmpty) return false;
            query.CompleteDependency();
            collisionWorld = query.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            return true;
        }

        /// <summary>The ground point under (or near above) position: a thin sphere cast down from RayStartHeight above it.</summary>
        public static bool TryFindGround(in CollisionWorld collisionWorld, float3 position, out float3 ground)
        {
            var filter = new CollisionFilter { BelongsTo = ~0u, CollidesWith = (uint)CollisionLayerHelper.Ground };
            bool hit = collisionWorld.SphereCast(position + new float3(0f, RayStartHeight, 0f), ProbeRadius, new float3(0f, -1f, 0f),
                                                 RayLength, out var closest, filter);
            ground = hit ? closest.Position : position;
            return hit;
        }

        /// <summary>How far below its position an entity's collider reaches (0 without a collider), at its rotation and scale.</summary>
        public static float BottomOffset(EntityManager entityManager, Entity entity)
        {
            if (!entityManager.HasComponent<PhysicsCollider>(entity)) return 0f;
            var collider = entityManager.GetComponentData<PhysicsCollider>(entity);
            if (!collider.IsValid) return 0f;
            var transform = entityManager.HasComponent<LocalTransform>(entity) ? entityManager.GetComponentData<LocalTransform>(entity) : LocalTransform.Identity;
            var aabb = collider.Value.Value.CalculateAabb(new RigidTransform(transform.Rotation, float3.zero), transform.Scale);
            return math.max(0f, -aabb.Min.y);
        }

        /// <summary>
        /// The position with its height set so a unit with this bottom offset stands on the ground. False when there's no
        /// ground; placed then has the unit's lowest point at position's height (not sunk into whatever floor is there).
        /// </summary>
        public static bool TryPlace(in CollisionWorld collisionWorld, float3 position, float bottomOffset, out float3 placed)
        {
            placed = position;
            if (!TryFindGround(collisionWorld, position, out var ground))
            {
                placed.y += bottomOffset + Skin;
                return false;
            }
            placed.y = ground.y + bottomOffset + Skin;
            return true;
        }

        /// <summary>
        /// The water surface under position, for units that live in water (Swimmer): false unless it's over unfrozen water
        /// (WaterGrid). A ray down the Water layer from a meter over the cell's ground, under the top of the water's tall
        /// blocker (as WaterIceSystem finds it).
        /// </summary>
        public static bool TryFindWater(EntityManager entityManager, in CollisionWorld collisionWorld, float3 position, out float3 surface)
        {
            surface = position;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<WaterGrid>());
            if (query.IsEmpty) return false;
            var gridEntity = query.GetSingletonEntity();
            var grid = entityManager.GetComponentData<WaterGrid>(gridEntity);
            int index = grid.CellAt(position);
            if (index < 0) return false;
            var cell = entityManager.GetBuffer<WaterCell>(gridEntity, true)[index];
            if (!cell.IsWater || cell.Frozen > 0f) return false;
            var top = new float3(position.x, cell.GroundY + 1f, position.z);
            var filter = new CollisionFilter { BelongsTo = ~0u, CollidesWith = (uint)CollisionLayerHelper.Water };
            if (!collisionWorld.CastRay(new RaycastInput { Start = top, End = top - new float3(0f, 4f, 0f), Filter = filter }, out var hit)) return false;
            surface = hit.Position;
            return true;
        }
    }
}
