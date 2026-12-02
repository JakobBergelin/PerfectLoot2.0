using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// On a rigid model's visual prefab root (next to the collider): bakes its RigidAnimationSet and links the bones.
/// Bones are the model's transforms in RigidAnimationSet.Bones order (RigidModelBuilder fills both).
/// </summary>
public class RigidAnimationAuthoring : MonoBehaviour
{
    public RigidAnimationSet Animation;
    public Transform[] Bones = Array.Empty<Transform>();

    public class Baker : Baker<RigidAnimationAuthoring>
    {
        public override void Bake(RigidAnimationAuthoring authoring)
        {
            DependsOn(authoring.Animation);
            if (authoring.Animation == null) return;
            if (authoring.Bones.Length != authoring.Animation.Bones.Count)
            {
                Debug.LogWarning($"{authoring.name}: {authoring.Bones.Length} bones but its animation has {authoring.Animation.Bones.Count}. Rebuild it with RigidModelBuilder.", authoring);
                return;
            }

            var entity = GetEntity(TransformUsageFlags.Dynamic);
            var blob = BuildBlob(authoring.Animation);
            AddBlobAsset(ref blob, out _);
            AddComponent(entity, new RigidAnimator { Animation = blob, Clip = RigidClip.Idle, FromClip = RigidClip.Idle, Blend = 1f });

            var bones = AddBuffer<RigidBone>(entity);
            foreach (var bone in authoring.Bones)
                bones.Add(new RigidBone { Value = bone != null ? GetEntity(bone, TransformUsageFlags.Dynamic) : Entity.Null });
        }

        static BlobAssetReference<RigidAnimationBlob> BuildBlob(RigidAnimationSet set)
        {
            using var builder = new BlobBuilder(Unity.Collections.Allocator.Temp);
            ref var root = ref builder.ConstructRoot<RigidAnimationBlob>();
            root.BoneCount = set.Bones.Count;
            int kinds = Enum.GetValues(typeof(RigidClip)).Length;
            var clips = builder.Allocate(ref root.Clips, kinds);
            var stretched = builder.Allocate(ref root.Stretched, set.Bones.Count);
            foreach (var clip in set.Clips)
            {
                int samples = clip.Frames * set.Bones.Count;
                if (clip.Frames <= 0 || clip.Positions.Count != samples || clip.Rotations.Count != samples || clip.Scales.Count != samples) continue;
                bool stretch = clip.Stretch != null && clip.Stretch.Count == samples;
                var stretches = builder.Allocate(ref clips[(int)clip.Kind].Stretch, stretch ? samples : 0);
                for (int i = 0; stretch && i < samples; i++)
                {
                    stretches[i] = clip.Stretch[i];
                    if (math.distancesq(stretches[i], new float3(1f)) > 1e-6f) stretched[i % set.Bones.Count] = true;
                }
                ref var target = ref clips[(int)clip.Kind];
                target.Length = clip.Length;
                target.SampleRate = clip.SampleRate;
                target.Loop = clip.Loop;
                target.Frames = clip.Frames;
                var positions = builder.Allocate(ref target.Positions, samples);
                var rotations = builder.Allocate(ref target.Rotations, samples);
                var scales = builder.Allocate(ref target.Scales, samples);
                for (int i = 0; i < samples; i++)
                {
                    positions[i] = clip.Positions[i];
                    rotations[i] = clip.Rotations[i];
                    scales[i] = clip.Scales[i];
                }
            }
            return builder.CreateBlobAssetReference<RigidAnimationBlob>(Unity.Collections.Allocator.Persistent);
        }
    }
}

/// <summary>
/// Baking: gives the bones some clip squashes or stretches (RigidAnimationBlob.Stretched) a PostTransformMatrix, which
/// RigidAnimationSystem writes the uneven scale into. Their children inherit it, like the model's own hierarchy.
/// </summary>
[WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
public partial struct RigidStretchBakingSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var add = new NativeList<Entity>(Allocator.Temp);
        foreach (var (animator, bones) in SystemAPI.Query<RefRO<RigidAnimator>, DynamicBuffer<RigidBone>>().WithOptions(EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities))
        {
            if (!animator.ValueRO.Animation.IsCreated) continue;
            ref var stretched = ref animator.ValueRO.Animation.Value.Stretched;
            for (int b = 0; b < bones.Length && b < stretched.Length; b++)
                if (stretched[b] && bones[b].Value != Entity.Null && !SystemAPI.HasComponent<PostTransformMatrix>(bones[b].Value))
                    add.Add(bones[b].Value);
        }
        foreach (var bone in add)
            state.EntityManager.AddComponentData(bone, new PostTransformMatrix { Value = float4x4.identity });
    }
}
