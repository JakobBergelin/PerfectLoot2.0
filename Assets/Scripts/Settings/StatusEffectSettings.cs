using System;
using Unity.Entities;
using UnityEngine;

/// <summary>Tuning of the status effects that damage types apply (bleed, burn, poison, chill, freeze, charge).</summary>
[CreateAssetMenu(fileName = "StatusEffectSettings", menuName = "Settings/StatusEffectSettings")]
public class StatusEffectSettings : ScriptableObject
{
    public StatusEffectConfig Values = new StatusEffectConfig
    {
        BleedDuration = 1.0f,
        BleedDamageHealthMultiplier = 0.05f,
        BurnDuration = 3.0f,
        PoisonDuration = 5.0f,
        PoisonDamagePerSecond = 3.0f,
        PoisonHealthRegenerationReduction = 0.5f,
        ChilledDamageMultiplier = 2.0f,
        ChillDuration = 4.0f,
        ChillMaxStacks = 100,
        ChillSlowPerStack = 0.005f,
        FrozenDuration = 2.0f,
        ChargedDamageMultiplier = 0.3f,
        ChargedRadius = 4.0f,
        WaterChillMultiplier = 3.0f,
        WaterFrozenMultiplier = 3.0f,
        WaterSpreadRate = 0.8f,
        WaterMoodStart = 0.7f,
        WaterMoodSwing = 0.1f,
        WaterMoodLean = 0.01f,
        WaterPoisonRange = 2.0f,
    };
}

/// <summary>Baked from StatusEffectSettings by GameSettingsAuthoring; read as a singleton.</summary>
[Serializable]
public struct StatusEffectConfig : IComponentData
{
    [Header("Bleed (physical)")]
    [Tooltip("Seconds each bleed lasts (every physical hit adds one)")]
    public float BleedDuration;
    [Tooltip("Fraction of current health dealt per second, per bleed")]
    public float BleedDamageHealthMultiplier;

    [Header("Burn (fire)")]
    [Tooltip("Seconds each burn lasts; the hit's damage is dealt again over this time")]
    public float BurnDuration;

    [Header("Poison")]
    [Tooltip("Seconds poison lasts; refreshed on every poison hit")]
    public float PoisonDuration;
    public float PoisonDamagePerSecond;
    [Tooltip("Share of health regeneration lost while poisoned (0.5 = 50%). The text in Poisoned.asset states it too.")]
    public float PoisonHealthRegenerationReduction;

    [Header("Chill / Freeze (cold)")]
    [Tooltip("Chill stacks per point of cold damage")]
    public float ChilledDamageMultiplier;
    [Tooltip("Seconds chill lasts after the last cold hit")]
    public float ChillDuration;
    [Tooltip("At this many stacks the unit freezes")]
    public int ChillMaxStacks;
    [Tooltip("Movement slow per chill stack (0.005 = 0.5%)")]
    public float ChillSlowPerStack;
    [Tooltip("Seconds a freeze lasts")]
    public float FrozenDuration;

    [Header("Charged (lightning)")]
    [Tooltip("Fraction of the hit's damage dealt by the charge")]
    public float ChargedDamageMultiplier;
    [Tooltip("Radius the charge jumps in")]
    public float ChargedRadius;

    [Header("Water (WaterElementSystems)")]
    [Tooltip("Water chills this many times as fast as a unit; it freezes at Chill Max Stacks, like a unit")]
    public float WaterChillMultiplier;
    [Tooltip("Water stays frozen this many times Frozen Duration (units stay frozen Frozen Duration)")]
    public float WaterFrozenMultiplier;
    [Tooltip("Per second, across each edge of poisoned water: the chance it spreads into clean water (times the body's mood) or the poisoned cell clears (times 1 - mood). Shore and ice count as edges for clearing")]
    public float WaterSpreadRate;
    [Tooltip("A poison hit lifts its body of water's mood (0 to 1) to at least this. Above 0.5 the poison leans to spreading, below to clearing")]
    public float WaterMoodStart;
    [Tooltip("Each second a poisoned body's mood moves at random by up to this, either way")]
    public float WaterMoodSwing;
    [Tooltip("Each second a poisoned body's mood also drops by this, so every outbreak ends")]
    public float WaterMoodLean;
    [Tooltip("Units this close (meters) to infected water get poisoned")]
    public float WaterPoisonRange;
}
