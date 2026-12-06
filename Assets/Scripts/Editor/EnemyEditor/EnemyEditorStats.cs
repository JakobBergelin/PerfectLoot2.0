using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The Enemy Editor's stats: which StatBlock fields it shows, how each is written and what it does at a value (armor and
/// resistances as the share of damage they take off, with the game's CombatSettings constants).
/// </summary>
public static class EnemyEditorStats
{
    public enum Format { Number, Percent, Multiplier, Resistance, Armor }

    public class Stat
    {
        public string Field;    // StatBlock field name
        public string Label;
        public Format Format;
        public string Tooltip;
        public float Baseline;  // Growth is measured from Baseline + value: Damage % multiplies hits by 1 + value
    }

    public static readonly Stat[] All =
    {
        new Stat { Field = nameof(StatBlock.Health), Label = "Health", Format = Format.Number },
        new Stat { Field = nameof(StatBlock.HealthRegeneration), Label = "Health Regen", Format = Format.Number, Tooltip = "Health per second" },
        new Stat { Field = nameof(StatBlock.Damage), Label = "Damage %", Format = Format.Percent, Baseline = 1f, Tooltip = "More damage on every hit it makes, of any type and from any skill" },
        new Stat { Field = nameof(StatBlock.AttackSpeed), Label = "Attack Speed", Format = Format.Multiplier, Tooltip = "Melee attacks, and the cooldowns of skills that use attack speed (1 = normal)" },
        new Stat { Field = nameof(StatBlock.CooldownReduction), Label = "Cooldown Red.", Format = Format.Percent },
        new Stat { Field = nameof(StatBlock.MovementSpeed), Label = "Movement", Format = Format.Number, Tooltip = "Meters per second" },
        new Stat { Field = nameof(StatBlock.Armor), Label = "Armor", Format = Format.Armor, Tooltip = "Takes Armor / (Armor + ArmorConstant) off physical hits" },
        new Stat { Field = nameof(StatBlock.ArmorPierce), Label = "Armor Pierce", Format = Format.Number, Tooltip = "Armor its physical hits ignore" },
        new Stat { Field = nameof(StatBlock.FireResistance), Label = "Fire Res.", Format = Format.Resistance },
        new Stat { Field = nameof(StatBlock.ColdResistance), Label = "Cold Res.", Format = Format.Resistance },
        new Stat { Field = nameof(StatBlock.LightningResistance), Label = "Lightning Res.", Format = Format.Resistance },
        new Stat { Field = nameof(StatBlock.PoisonResistance), Label = "Poison Res.", Format = Format.Resistance },
        new Stat { Field = nameof(StatBlock.AllResistance), Label = "All Res.", Format = Format.Number, Tooltip = "Added to each of the four resistances" },
        new Stat { Field = nameof(StatBlock.BlockChance), Label = "Block Chance", Format = Format.Percent },
        new Stat { Field = nameof(StatBlock.DodgeChance), Label = "Dodge Chance", Format = Format.Percent },
        new Stat { Field = nameof(StatBlock.Resource), Label = "Resource", Format = Format.Number },
        new Stat { Field = nameof(StatBlock.ResourceRegeneration), Label = "Resource Regen", Format = Format.Number, Tooltip = "Resource per second" },
        new Stat { Field = nameof(StatBlock.ResourceSteal), Label = "Resource Steal", Format = Format.Number, Tooltip = "Resource taken from its target on every hit" },
    };

    // CombatSettings' constants, read once per editor session (the asset rarely changes)
    static float? _armorConstant, _resistanceConstant;

    public static float ArmorConstant { get { LoadConstants(); return _armorConstant.Value; } }
    public static float ResistanceConstant { get { LoadConstants(); return _resistanceConstant.Value; } }

    static void LoadConstants()
    {
        if (_armorConstant != null) return;
        var guid = AssetDatabase.FindAssets("t:CombatSettings").FirstOrDefault();
        var settings = guid != null ? AssetDatabase.LoadAssetAtPath<CombatSettings>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        _armorConstant = settings != null ? settings.Values.ArmorConstant : 100f;
        _resistanceConstant = settings != null ? settings.Values.ElementalResistanceConstant : 20f;
    }

    /// <summary>A stat's value on a StatBlock (armor and other ints as floats).</summary>
    public static float Get(StatBlock block, Stat stat)
    {
        object value = typeof(StatBlock).GetField(stat.Field).GetValue(block);
        return Convert.ToSingle(value);
    }

    /// <summary>The stat's value at a difficulty: base + perDifficulty for each difficulty above 1 (EnemyDefinition.StatsAt).</summary>
    public static float At(float baseValue, float perDifficulty, int difficulty) => baseValue + perDifficulty * Mathf.Max(0, difficulty - 1);

    public static string Text(Stat stat, float value) => stat.Format switch
    {
        Format.Percent => (value * 100f).ToString("0.#") + "%",
        Format.Multiplier => "×" + value.ToString("0.##"),
        _ => value.ToString("0.##"),
    };

    /// <summary>What a value does, for tooltips: the share of damage armor or a resistance takes off (allResistance added).</summary>
    public static string Effect(Stat stat, float value, float allResistance)
    {
        switch (stat.Format)
        {
            case Format.Armor:
                return $"{CombatConfig.Mitigation(value, ArmorConstant) * 100f:0}% less physical damage";
            case Format.Resistance:
            {
                float mitigation = CombatConfig.ElementalMitigation(value + allResistance, ResistanceConstant);
                return mitigation >= 0f ? $"{mitigation * 100f:0}% less damage (with All Res.)" : $"{-mitigation * 100f:0}% more damage (with All Res.)";
            }
            case Format.Percent when stat.Field == nameof(StatBlock.Damage):
                return $"hits deal ×{1f + value:0.##}";
            default:
                return null;
        }
    }

    // ---------- Effective health ----------

    /// <summary>The damage types effective health is worked out for, with the stat that defends against each.</summary>
    public static readonly (string Label, string Defense)[] DamageTypes =
    {
        ("Physical", nameof(StatBlock.Armor)),
        ("Fire", nameof(StatBlock.FireResistance)),
        ("Cold", nameof(StatBlock.ColdResistance)),
        ("Lightning", nameof(StatBlock.LightningResistance)),
        ("Poison", nameof(StatBlock.PoisonResistance)),
    };

    public const string EffectiveHealthNote = "Dodge counts as if every hit could be dodged (damage over time can't be). " +
                                              "Block is left out: it takes a flat amount off a hit, so it depends on the hit.";

    // Share of a damage type's hits the stats take off (negative: extra damage taken, from a negative resistance)
    static float Mitigation(StatBlock stats, int type) => type == 0
        ? CombatConfig.Mitigation(stats.Armor, ArmorConstant)
        : CombatConfig.ElementalMitigation(Convert.ToSingle(typeof(StatBlock).GetField(DamageTypes[type].Defense).GetValue(stats)) + stats.AllResistance, ResistanceConstant);

    static float Dodge(StatBlock stats) => Mathf.Clamp(stats.DodgeChance, 0f, 0.95f);

    /// <summary>Damage of a type (index into DamageTypes) it takes to kill: Health / (1 - mitigation) / (1 - dodge).</summary>
    public static float EffectiveHealth(StatBlock stats, int type) =>
        stats.Health / Mathf.Max(0.05f, 1f - Mitigation(stats, type)) / (1f - Dodge(stats));

    /// <summary>The weakest damage type's effective health, and which type that is.</summary>
    public static (float Value, int Type) LowestEffectiveHealth(StatBlock stats)
    {
        int lowest = 0;
        for (int type = 1; type < DamageTypes.Length; type++)
            if (EffectiveHealth(stats, type) < EffectiveHealth(stats, lowest)) lowest = type;
        return (EffectiveHealth(stats, lowest), lowest);
    }

    /// <summary>How an effective health comes about, for tooltips.</summary>
    public static string EffectiveHealthTooltip(StatBlock stats, int type)
    {
        float mitigation = Mitigation(stats, type);
        string defense = mitigation >= 0f ? $"{mitigation * 100f:0}% less {DamageTypes[type].Label.ToLower()} damage"
                                          : $"{-mitigation * 100f:0}% more {DamageTypes[type].Label.ToLower()} damage";
        return $"{DamageTypes[type].Label}: {EffectiveHealth(stats, type):0.#}\nHealth {stats.Health:0.##}, {defense}, " +
               $"{Dodge(stats) * 100f:0.#}% dodge\n{EffectiveHealthNote}";
    }

    /// <summary>
    /// Tint for a value against difficulty 1's: warm the more it has grown, cool the more it has shrunk, clear when unchanged.
    /// A stat growing from 0 counts as grown a lot.
    /// </summary>
    public static Color GrowthTint(Stat stat, float first, float value) => GrowthTint(first + stat.Baseline, value + stat.Baseline);

    public static Color GrowthTint(float first, float value)
    {
        if (Mathf.Approximately(first, value)) return Color.clear;
        float ratio = Mathf.Abs(first) > 0.0001f ? value / first : (value > first ? 8f : 0.125f);
        if (first < 0f) ratio = 1f / Mathf.Max(ratio, 0.0001f);     // A negative stat moving toward 0 shrinks
        float strength = Mathf.Clamp01(Mathf.Abs(Mathf.Log(Mathf.Max(ratio, 0.0001f), 2f)) / 3f);    // x8 or /8 = full
        var color = ratio >= 1f ? new Color(1f, 0.5f, 0.1f) : new Color(0.25f, 0.55f, 1f);
        color.a = 0.12f + 0.5f * strength;
        return color;
    }
}
