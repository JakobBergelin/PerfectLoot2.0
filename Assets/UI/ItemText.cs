using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Equipment;
using UnityEngine;

/// <summary>
/// Rich text for rolled items, shared by the character panel tooltip, the item database panel and the drop popup:
/// fixed stats, affixes with the range they can roll at the item's rarity, and the Legendary/Unique power.
/// </summary>
public static class ItemText
{
    public const string RangeColor = "#8A8F99";
    public const string BetterColor = "#4CC94C";
    public const string WorseColor = "#E05050";

    public static Color TitleColor(Item item) => RarityColors.Get(item.Rarity) ?? Color.white;

    public static string Subtitle(Item item) => $"{item.Rarity} {item.BaseItem.TypeName}";

    /// <summary>One line of an item's stats: rich text, and the affix it's about (for its icon; null for other lines).</summary>
    public struct StatLine
    {
        public string Text;
        public Affix? Affix;
        public bool Wide;       // Not part of the stat column (the power, notes): no icon space
        public Sprite Icon;     // Beside a wide line: a power's icon by its name
    }

    /// <summary>The item's stats as text (Lines joined), for places without icons.</summary>
    public static string Body(Item item, Item compareTo = null) => string.Join("\n", Lines(item, compareTo).Select(line => line.Text));

    /// <summary>
    /// The item's stats, a line each. With compareTo, each affix gets its difference to compareTo's total of that affix
    /// (green better, red worse), affixes compareTo lacks are marked new, and affixes this item lacks are listed as missing.
    /// </summary>
    /// Compact leaves out what every item of the kind shares (its fixed stats and flavor text), for cards side by side.
    public static List<StatLine> Lines(Item item, Item compareTo = null, bool compact = false)
    {
        var lines = new List<StatLine>();
        var settings = LootGenerationManager.Instance != null ? LootGenerationManager.Instance.GenerationSettings : null;
        var compared = new HashSet<Affix>();

        // Always the same order (AffixOrder): the slot's intrinsic stats, its fixed values (muted, e.g. a weapon's
        // cooldown and reach), the base affixes, then the rolled affixes
        var intrinsic = new HashSet<Affix>(item.BaseItem.AllRanges.Where(r => r.Source == AffixSource.Intrinsic).Select(r => r.Affix));
        var baseAffixes = item.BaseAffixes ?? new List<Rolled>();
        AddAffixes(lines, item, Sorted(baseAffixes.Where(rolled => intrinsic.Contains(rolled.Affix))), isBaseAffix: true, settings, compareTo, compared);
        foreach (var line in compact ? Enumerable.Empty<string>() : item.BaseItem.FixedStatLines)
            lines.Add(new StatLine { Text = $"<color={RangeColor}>{line}</color>" });
        AddAffixes(lines, item, Sorted(baseAffixes.Where(rolled => !intrinsic.Contains(rolled.Affix))), isBaseAffix: true, settings, compareTo, compared);
        AddAffixes(lines, item, Sorted(item.RollableAffixes), isBaseAffix: false, settings, compareTo, compared);

        if (compareTo != null)
        {
            foreach (var rolled in Sorted(AllAffixes(compareTo).Where(rolled => Total(item, rolled.Affix) == null)))
                lines.Add(new StatLine { Text = $"<color={WorseColor}>Missing: {Signed(rolled.Affix, rolled.Value)} {AffixName(rolled.Affix)}</color>", Affix = rolled.Affix });
        }

        // Legendary/Unique power: name in the item's rarity color, then its description with the numbers filled in
        if (item.BaseItem is ILegendaryItem legendary && legendary.Power != null)
        {
            var color = ColorUtility.ToHtmlStringRGB(TitleColor(item));
            if (lines.Count > 0) lines.Add(new StatLine { Text = "", Wide = true });
            lines.Add(new StatLine { Text = $"<b><color=#{color}>{legendary.Power.DisplayName}</color></b>", Wide = true, Icon = legendary.Power.Icon });
            lines.Add(new StatLine { Text = legendary.Power.FormattedDescription?.TrimEnd() ?? "", Wide = true });
        }

        // Failed a check when loaded (ItemValidation): kept, but it won't count for leaderboards
        if (item.Unverified)
        {
            if (lines.Count > 0) lines.Add(new StatLine { Text = "", Wide = true });
            lines.Add(new StatLine { Text = $"<color={WorseColor}>Unverified</color>", Wide = true });
        }
        if (lines.Count == 0) lines.Add(new StatLine { Text = "No stats", Wide = true });

        // Flavor text: muted and always last
        if (!compact && !string.IsNullOrEmpty(item.BaseItem.Flavor))
        {
            lines.Add(new StatLine { Text = "", Wide = true });
            lines.Add(new StatLine { Text = $"<i><color={RangeColor}>{item.BaseItem.Flavor}</color></i>", Wide = true });
        }
        return lines;
    }

    /// <summary>
    /// What an item of this kind and rarity can roll, a line each: its always-on affixes with their ranges, its fixed
    /// stats, then the rollable affixes it picks from ("Rolls 3 of"), the power and the flavor text.
    /// </summary>
    public static List<StatLine> PossibleLines(ItemKey key)
    {
        var lines = new List<StatLine>();
        var kind = key.BaseItem;
        var settings = LootGenerationManager.Instance != null ? LootGenerationManager.Instance.GenerationSettings : null;
        var ranges = kind.AllRanges.ToList();

        AddRanges(lines, kind, key.Rarity, ranges.Where(range => range.Source == AffixSource.Intrinsic), true, settings);
        foreach (var line in kind.FixedStatLines)
            lines.Add(new StatLine { Text = $"<color={RangeColor}>{line}</color>" });
        AddRanges(lines, kind, key.Rarity, ranges.Where(range => range.Source == AffixSource.Base), true, settings);

        var rollable = ranges.Where(range => range.Source == AffixSource.Rollable).ToList();
        int count = kind.RollableAffixCount(key.Rarity);
        if (count > 0 && rollable.Count > 0)
        {
            lines.Add(new StatLine { Text = "", Wide = true });
            lines.Add(new StatLine { Text = count >= rollable.Count ? "<b>Rolls all of</b>" : $"<b>Rolls {count} of</b>", Wide = true });
            AddRanges(lines, kind, key.Rarity, rollable, false, settings);
        }

        if (kind is ILegendaryItem legendary && legendary.Power != null)
        {
            var color = ColorUtility.ToHtmlStringRGB(RarityColors.Get(key.Rarity) ?? Color.white);
            lines.Add(new StatLine { Text = "", Wide = true });
            lines.Add(new StatLine { Text = $"<b><color=#{color}>{legendary.Power.DisplayName}</color></b>", Wide = true, Icon = legendary.Power.Icon });
            lines.Add(new StatLine { Text = legendary.Power.FormattedDescription?.TrimEnd() ?? "", Wide = true });
        }
        if (!string.IsNullOrEmpty(kind.Flavor))
        {
            lines.Add(new StatLine { Text = "", Wide = true });
            lines.Add(new StatLine { Text = $"<i><color={RangeColor}>{kind.Flavor}</color></i>", Wide = true });
        }
        return lines;
    }

    // "Strength  150 – 180"
    static void AddRanges(List<StatLine> lines, RollableItem kind, Rarity rarity, IEnumerable<(Affix Affix, RollRange Range, AffixSource Source)> ranges,
                          bool isBaseAffix, GenerationSettings settings)
    {
        foreach (var (affix, _, _) in ranges.OrderBy(range => AffixOrder.Index(range.Affix)))
        {
            if (!kind.TryGetRollRange(affix, isBaseAffix, rarity, settings, out float min, out float max)) continue;
            string values = Mathf.Approximately(min, max) ? Signed(affix, min) : $"{Signed(affix, min)} – {Format(affix, max)}";
            lines.Add(new StatLine { Text = $"{values} {AffixName(affix)}", Affix = affix });
        }
    }

    /// <summary>True when an item of this kind and rarity can have the affix (always-on, or among those it rolls).</summary>
    public static bool CanRoll(ItemKey key, Affix affix) =>
        key.BaseItem.AllRanges.Any(range => range.Affix == affix &&
                                            (range.Source != AffixSource.Rollable || key.BaseItem.RollableAffixCount(key.Rarity) > 0));

    // "+177 Strength  [150 – 180]": the range this affix could roll on this item at its rarity, muted
    static void AddAffixes(List<StatLine> lines, Item item, IEnumerable<Rolled> affixes, bool isBaseAffix, GenerationSettings settings,
                           Item compareTo, HashSet<Affix> compared)
    {
        foreach (var rolled in affixes)
        {
            var sb = new StringBuilder($"{Signed(rolled.Affix, rolled.Value)} {AffixName(rolled.Affix)}");
            if (item.BaseItem.TryGetRollRange(rolled.Affix, isBaseAffix, item.Rarity, settings, out float min, out float max))
                sb.Append($"  <color={RangeColor}>[{Format(rolled.Affix, min)} – {Format(rolled.Affix, max)}]</color>");
            // The difference goes on the affix's first line; totals cover affixes that appear more than once
            if (compareTo != null && compared.Add(rolled.Affix))
                sb.Append("  " + Difference(rolled.Affix, Total(item, rolled.Affix) ?? 0f, Total(compareTo, rolled.Affix)));
            lines.Add(new StatLine { Text = sb.ToString(), Affix = rolled.Affix });
        }
    }

    static string Difference(Affix affix, float value, float? other)
    {
        if (other == null) return $"<color={BetterColor}>(new)</color>";
        float delta = value - other.Value;
        if (Mathf.Approximately(delta, 0f)) return $"<color={RangeColor}>(=)</color>";
        return delta > 0f
            ? $"<color={BetterColor}>(+{Format(affix, delta)})</color>"
            : $"<color={WorseColor}>(-{Format(affix, -delta)})</color>";
    }

    // Stable, so an affix rolled twice keeps its two lines in roll order
    static IEnumerable<Rolled> Sorted(IEnumerable<Rolled> affixes) =>
        (affixes ?? Enumerable.Empty<Rolled>()).OrderBy(rolled => AffixOrder.Index(rolled.Affix));

    static IEnumerable<Rolled> AllAffixes(Item item) =>
        (item.BaseAffixes ?? Enumerable.Empty<Rolled>()).Concat(item.RollableAffixes ?? Enumerable.Empty<Rolled>());

    /// <summary>The summed value of an affix on an item, or null when the item doesn't have it.</summary>
    static float? Total(Item item, Affix affix)
    {
        float? total = null;
        foreach (var rolled in AllAffixes(item))
            if (rolled.Affix == affix) total = (total ?? 0f) + rolled.Value;
        return total;
    }

    public static bool HasAffix(Item item, Affix affix) => AllAffixes(item).Any(rolled => rolled.Affix == affix);

    // Affixes rolled as fractions (0.1 = 10%); the rest are flat values
    public static bool IsPercentAffix(Affix affix) => affix switch
    {
        Affix.MovementSpeed or Affix.BlockChance or Affix.CooldownReduction or Affix.ResourceCostReduction or
        Affix.DodgeChance or Affix.AttackSpeed or Affix.Damage or Affix.AreaOfEffect or
        Affix.CriticalChance or Affix.CriticalDamage or Affix.BuffDuration or Affix.ProjectileSpeed or
        Affix.ElementalDamage or Affix.FireDamage or Affix.ColdDamage or Affix.LightningDamage or Affix.PoisonDamage or
        Affix.ProjectileDamageReduction or Affix.MeleeDamageReduction or Affix.Knockback => true,
        _ => false
    };

    public static string Format(Affix affix, float value) =>
        IsPercentAffix(affix) ? (value * 100f).ToString("0.#") + "%" : value.ToString("0.#");

    /// <summary>The value with its sign: "+5" or "-5".</summary>
    public static string Signed(Affix affix, float value) => (value < 0f ? "" : "+") + Format(affix, value);

    public static string AffixName(Affix affix) => SplitWords(affix.ToString());

    public static string SplitWords(string name) => Regex.Replace(name, "(\\B[A-Z])", " $1");
}
