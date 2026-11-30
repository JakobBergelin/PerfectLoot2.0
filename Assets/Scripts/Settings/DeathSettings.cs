using Unity.Entities;
using UnityEngine;

/// <summary>How enemies' bodies go when they die (DeathStyles, DeathEffectSystem, DeathPieceSystem). Baked by GameSettingsAuthoring.</summary>
[CreateAssetMenu(fileName = "DeathSettings", menuName = "Settings/DeathSettings")]
public class DeathSettings : ScriptableObject
{
    [Header("How far the parts fly")]
    [Tooltip("m/s every part flies off with, outward from the body")]
    public float BaseSpeed = 2f;
    [Tooltip("m/s along the hit per unit of its Hit Force")]
    public float ForceSpeed = 0.6f;
    [Tooltip("m/s along the hit when the kill dealt a whole max health more than was left")]
    public float OverkillSpeed = 6f;
    [Tooltip("m/s along the hit added by a crit")]
    public float CritSpeed = 2f;
    [Tooltip("The most m/s along the hit")]
    public float MaxSpeed = 12f;
    [Tooltip("m/s upward every part gets, plus this share of its speed along the hit")]
    public float Lift = 2.5f;
    [Range(0f, 1f)] public float LiftShare = 0.35f;
    [Tooltip("Radians per second parts spin at most")]
    public float Spin = 9f;

    [Header("Hard kills break at once")]
    [Tooltip("Hit Force from which a kill is hard")]
    public float StrongForce = 3f;
    [Tooltip("Share of max health dealt past zero from which a kill is hard")]
    [Range(0f, 1f)] public float StrongOverkill = 0.3f;

    [Header("Styles")]
    [Tooltip("Seconds a shattering body stands frozen before it bursts")]
    public float ShatterHold = 0.3f;
    [Tooltip("Seconds ice takes to cover it")]
    public float IceTime = 0.12f;
    [Tooltip("Seconds a burning body chars at least, while it plays its Death clip")]
    public float BurnTime = 0.9f;

    [Header("Pieces")]
    [Tooltip("Seconds pieces lie around, before they shrink away")]
    public float PieceLife = 2.2f;
    [Tooltip("Seconds pieces take to shrink away")]
    public float ShrinkTime = 0.35f;
    [Tooltip("Seconds burnt pieces last: they crumble at once")]
    public float AshLife = 0.7f;
    [Tooltip("The most pieces at once: past it, deaths break into fewer, bigger pieces")]
    public int MaxPieces = 300;

    [Header("Kill feel")]
    [Tooltip("Seconds the pieces of a hard kill hang still before they fly")]
    public float KillPause = 0.07f;
    [Range(0f, 1f)] public float FlashStrength = 0.85f;
    [Tooltip("Seconds the white death flash takes to fade")]
    public float FlashTime = 0.25f;
    [Tooltip("Camera trauma of a kill by this machine's players, of a hard kill, and of a boss")]
    [Range(0f, 1f)] public float KillShake = 0.08f;
    [Range(0f, 1f)] public float StrongKillShake = 0.18f;
    [Range(0f, 1f)] public float BossKillShake = 0.6f;

    public DeathConfig ToConfig() => new DeathConfig
    {
        BaseSpeed = BaseSpeed, ForceSpeed = ForceSpeed, OverkillSpeed = OverkillSpeed, CritSpeed = CritSpeed, MaxSpeed = MaxSpeed,
        Lift = Lift, LiftShare = LiftShare, Spin = Spin,
        StrongForce = StrongForce, StrongOverkill = StrongOverkill,
        ShatterHold = ShatterHold, IceTime = IceTime, BurnTime = BurnTime,
        PieceLife = PieceLife, ShrinkTime = ShrinkTime, AshLife = AshLife, MaxPieces = MaxPieces,
        KillPause = KillPause, FlashStrength = FlashStrength, FlashTime = FlashTime,
        KillShake = KillShake, StrongKillShake = StrongKillShake, BossKillShake = BossKillShake,
    };
}

/// <summary>Baked from DeathSettings by GameSettingsAuthoring; read as a singleton. Without one, enemies die the plain way.</summary>
public struct DeathConfig : IComponentData
{
    public float BaseSpeed, ForceSpeed, OverkillSpeed, CritSpeed, MaxSpeed;
    public float Lift, LiftShare, Spin;
    public float StrongForce, StrongOverkill;
    public float ShatterHold, IceTime, BurnTime;
    public float PieceLife, ShrinkTime, AshLife;
    public int MaxPieces;
    public float KillPause, FlashStrength, FlashTime;
    public float KillShake, StrongKillShake, BossKillShake;
}
