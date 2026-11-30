using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

/// <summary>
/// How an enemy's body goes when it dies, chosen by the host from the killing hit (DeathStyles.Choose) and played on every
/// machine (DeathEffectSystem). Replicated in NetUnitFeedback: add new values at the end.
/// </summary>
public enum DeathStyle : byte
{
    None = 0,           // The plain death: its Death clip, then it sinks (players, companions)
    BreakApart = 1,     // Its parts fly off the way the hit went; a weak kill plays its Death clip first
    Shatter = 2,        // Frozen still under ice, then it bursts into icy parts
    Burn = 3,           // Chars from the edges while it plays its Death clip, then crumbles to ash
}

/// <summary>What a body is made of: how its parts bounce and fall (DeathPieces.Feel). Stored in assets: add new values at the end.</summary>
public enum DeathMaterial : byte
{
    Flesh = 0,
    Bone = 1,
    Stone = 2,
    Slime = 3,
    Spirit = 4,
}

/// <summary>
/// On a dying enemy (with RigidDeath): its death style and the hit that decided it. DeathEffectSystem ramps its look
/// (DeathLook on its parts) and breaks it into DeathPieces BreakAt seconds after it died.
/// </summary>
public struct DeathEffect : IComponentData
{
    public DeathStyle Style;
    public bool Strong;             // A hard kill: breaks at once, flies further, shakes more
    public float2 Direction;        // Horizontal, the way the parts fly (zero: just outward)
    public float Speed;             // m/s the parts fly off with along Direction
    public Entity Killer;           // The player whose hit killed it (companions' hits count for their owner), or Null
    public float BreakAt;           // Seconds after dying it breaks (DeathStyles.BreakTime)
    public float Elapsed;
    public bool Started, Broken;
}

/// <summary>A dying enemy's visible meshes (its bones and what they carry), gathered when its death effect starts.</summary>
public struct DeathPart : IBufferElementData
{
    public Entity Value;
}

/// <summary>
/// PL_Comic's _DeathLook on a mesh of a dying enemy or one of its pieces: x ice (0-1), y char (0-1.2, ember edge in
/// front), w white flash (0-1). Added when a death effect starts; without it the material's own (zero) is used.
/// </summary>
[MaterialProperty("_DeathLook")]
public struct DeathLook : IComponentData
{
    public float4 Value;
}

/// <summary>
/// A part of a dead body flying off (a copy of its mesh, no longer in its hierarchy): DeathPieceSystem moves, spins and
/// bounces it on the ground, then shrinks it away. Purely visual and local to each machine.
/// </summary>
public struct DeathPiece : IComponentData
{
    public float3 Velocity;
    public float3 SpinAxis;
    public float SpinSpeed;         // Radians per second
    public float3 Center;           // The mesh's centre in its own space: it spins around it
    public float Radius;            // Meters from the centre to the ground when it lies there
    public float Ground;            // Height of the ground under it (far below when there is none: it falls away)
    public float2 Probe;            // Where Ground was probed (DeathPieceSystem probes again a meter away)
    public float Hold;              // Seconds it hangs still first (the kill pause)
    public float Age, Life, ShrinkTime;
    public float Scale;             // Its scale when it broke off
    public float Bounce, Gravity;   // From its DeathMaterial
}
