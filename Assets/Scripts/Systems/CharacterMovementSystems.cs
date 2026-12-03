using Unity.Burst;
using Unity.Entities;
using UnityEngine;
using Unity.Transforms;
using Unity.Mathematics;
using Unity.Physics;

[BurstCompile]
[UpdateInGroup(typeof(MovementSystemGroup))]
public partial class CharacterMovementSystem : SystemBase
{
    // TODO use midframe commandbuffer
    private BeginInitializationEntityCommandBufferSystem _beginInitializationEntityCommandBufferSystem;
    
    [BurstCompile]
    protected override void OnCreate()
    {
        _beginInitializationEntityCommandBufferSystem = World.GetExistingSystemManaged<BeginInitializationEntityCommandBufferSystem>();
        RequireForUpdate<MovementConfig>();
    }

    [BurstCompile]
    protected override void OnUpdate()
    {
        var commandBuffer = _beginInitializationEntityCommandBufferSystem.CreateCommandBuffer();
        var movementConfig = SystemAPI.GetSingleton<MovementConfig>();
        foreach (var(movementSpeed, inputs, transform, velocity, entity) in SystemAPI.Query<RefRO<MovementSpeed>, RefRO<InputsData>, RefRW<LocalTransform>, RefRW<UnitMotion>>().WithNone<Companion>().WithEntityAccess())
        {
            float3 position = transform.ValueRO.Position;
            bool moving = false;

            // Effects: slows lower the speed, Frozen and similar stop moving and turning; so does flying with Ball Lightning
            // charging, rolling with Sonic Ball or hooking with Hookshot Slash (their systems move and turn the unit)
            var modifiers = SystemAPI.HasComponent<MovementModifiers>(entity) ? SystemAPI.GetComponent<MovementModifiers>(entity) : new MovementModifiers { SpeedMultiplier = 1f };
            bool flying = (SystemAPI.HasComponent<BallLightning>(entity) && SystemAPI.GetComponent<BallLightning>(entity).Flying)
                       || (SystemAPI.HasComponent<Charge>(entity) && SystemAPI.GetComponent<Charge>(entity).Charging)
                       || (SystemAPI.HasComponent<Leap>(entity) && SystemAPI.GetComponent<Leap>(entity).Airborne)
                       || (SystemAPI.HasComponent<Lunge>(entity) && SystemAPI.GetComponent<Lunge>(entity).Lunging)
                       || (SystemAPI.HasComponent<SonicBall>(entity) && SystemAPI.GetComponent<SonicBall>(entity).Rolling)
                       || (SystemAPI.HasComponent<HookshotSlash>(entity) && SystemAPI.GetComponent<HookshotSlash>(entity).State != HookshotState.Idle)
                       || (SystemAPI.HasComponent<PhantomEdgeFlurry>(entity) && SystemAPI.GetComponent<PhantomEdgeFlurry>(entity).Active);
            // Tesla Coil locks the unit in place; that still counts as standing still
            bool rooted = SystemAPI.HasComponent<TeslaCoil>(entity) && SystemAPI.GetComponent<TeslaCoil>(entity).Channeling;
            bool wantsToMove = !modifiers.PreventsActions && !flying && !rooted && (inputs.ValueRO.Move.x != 0.0f || inputs.ValueRO.Move.y != 0.0f);
            // Players walk and turn in the prediction loop (PlayerMoveSystem); only whether they stand still is worked out here
            if (SystemAPI.HasComponent<Player>(entity) && SystemAPI.HasComponent<PredictedMove>(entity))
            {
                moving = wantsToMove;
            }
            else if(wantsToMove)
            {
                position.x += inputs.ValueRO.Move.x;
                position.z += inputs.ValueRO.Move.y;
                var direction = Vector3.Normalize(position - transform.ValueRW.Position);

                var newQuaternion = Quaternion.LookRotation(direction, Vector3.up);

                float speed = movementConfig.MovementSpeed * (1.0f + movementSpeed.ValueRO.Value);
                if(!SystemAPI.HasComponent<DisableTurning>(entity))
                {
                    transform.ValueRW.Rotation = Quaternion.RotateTowards(transform.ValueRO.Rotation, newQuaternion, movementConfig.RotationSpeed * SystemAPI.Time.DeltaTime);
                    speed = math.remap(0.0f, 180.0f, movementConfig.MovementSpeed * (1.0f + movementSpeed.ValueRO.Value) , 0.0f, Quaternion.Angle(transform.ValueRW.Rotation, newQuaternion));
                }

                // Horizontal only: UnitMoverSystem moves it, colliding and following the floor
                speed *= modifiers.SpeedMultiplier;
                velocity.ValueRW.Velocity = new float3(direction.x * speed, 0f, direction.z * speed);
                moving = true;
            }
            else
            {
                // Stop when there is no input
                velocity.ValueRW.Velocity = float3.zero;
            }

            // Ball Lightning, Sonic Ball and Hookshot Slash move the unit themselves: that isn't standing still either
            bool standingStill = !moving && !flying;
            if(standingStill && !SystemAPI.HasComponent<StandingStill>(entity))
            {
                commandBuffer.AddComponent<StandingStill>(entity);
            }
            else if(!standingStill && SystemAPI.HasComponent<StandingStill>(entity))
            {
                commandBuffer.RemoveComponent<StandingStill>(entity);
            }
        }
    }
}