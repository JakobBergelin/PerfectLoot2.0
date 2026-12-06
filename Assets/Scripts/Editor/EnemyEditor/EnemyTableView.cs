using System.Collections.Generic;
using System.Linq;
using Enemies;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The Enemy Editor's Table tab: one row per enemy, the values at one difficulty. First its effective health against each
/// damage type and the lowest of them, then (optionally) one column per stat that any listed enemy has. Cells are tinted by
/// how much the value has grown since difficulty 1; hover for details. The header row and the name column stay in place
/// while the cells scroll.
/// </summary>
public class EnemyTableView
{
    const float NameWidth = 160f;
    const float ColumnWidth = 78f;
    const float HeaderHeight = 22f;
    const float RowHeight = 20f;

    // A column: header, header tooltip, and the cell for an enemy (null leaves it blank)
    class Column
    {
        public string Label, Tooltip;
        public System.Func<EnemyDefinition, (string Text, Color Tint, string Tooltip)?> Cell;
    }

    Vector2 _scroll;

    /// <summary>Draws the table; returns the enemy whose name was clicked, or null.</summary>
    public EnemyDefinition Draw(List<EnemyDefinition> enemies, int difficulty, bool showStats)
    {
        if (enemies.Count == 0)
        {
            EditorGUILayout.HelpBox("No enemies match the filters.", MessageType.Info);
            return null;
        }
        EditorGUILayout.LabelField($"Values at difficulty {difficulty}. Effective health: the damage of a type it takes to kill. " +
                                   "Tint: warm = grown since difficulty 1, cool = shrunk. Hover a cell for details; click a name to edit the enemy.",
                                   EditorStyles.wordWrappedMiniLabel);

        var columns = EffectiveHealthColumns(difficulty);
        int effectiveColumns = columns.Count;
        if (showStats) columns.AddRange(StatColumns(enemies, difficulty));
        var center = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
        var header = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = true };

        var area = GUILayoutUtility.GetRect(0f, float.MaxValue, 0f, float.MaxValue, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        var content = new Rect(0, 0, columns.Count * ColumnWidth, enemies.Count * RowHeight);
        var cellsView = new Rect(area.x + NameWidth, area.y + HeaderHeight, area.width - NameWidth, area.height - HeaderHeight);
        _scroll = GUI.BeginScrollView(cellsView, _scroll, content);
        for (int r = 0; r < enemies.Count; r++)
        {
            if (r % 2 == 1) EditorGUI.DrawRect(new Rect(0, r * RowHeight, content.width, RowHeight), new Color(1, 1, 1, 0.03f));
            for (int c = 0; c < columns.Count; c++)
            {
                var value = columns[c].Cell(enemies[r]);
                if (value == null) continue;
                var cell = new Rect(c * ColumnWidth, r * RowHeight, ColumnWidth, RowHeight);
                if (value.Value.Tint.a > 0f) EditorGUI.DrawRect(new Rect(cell.x + 1, cell.y + 1, cell.width - 2, cell.height - 2), value.Value.Tint);
                GUI.Label(cell, new GUIContent(value.Value.Text, $"{enemies[r].DisplayName} · {columns[c].Label}\n{value.Value.Tooltip}"), center);
            }
        }
        // A line between the effective health and the stats
        if (effectiveColumns < columns.Count)
            EditorGUI.DrawRect(new Rect(effectiveColumns * ColumnWidth - 1, 0, 2, content.height), new Color(0, 0, 0, 0.4f));
        GUI.EndScrollView();

        // Header row and name column, following the scroll
        GUI.BeginClip(new Rect(area.x + NameWidth, area.y, area.width - NameWidth, HeaderHeight));
        for (int c = 0; c < columns.Count; c++)
            GUI.Label(new Rect(c * ColumnWidth - _scroll.x, 0, ColumnWidth, HeaderHeight), new GUIContent(columns[c].Label, columns[c].Tooltip), header);
        GUI.EndClip();
        EditorGUI.DrawRect(new Rect(area.x, area.y + HeaderHeight - 1, area.width, 1), new Color(0, 0, 0, 0.4f));

        EnemyDefinition clicked = null;
        GUI.BeginClip(new Rect(area.x, area.y + HeaderHeight, NameWidth, area.height - HeaderHeight));
        for (int r = 0; r < enemies.Count; r++)
        {
            var rect = new Rect(4, r * RowHeight - _scroll.y, NameWidth - 8, RowHeight);
            if (GUI.Button(rect, enemies[r].DisplayName, EditorStyles.label)) clicked = enemies[r];
        }
        GUI.EndClip();
        return clicked;
    }

    // Effective health against each damage type, then the lowest
    static List<Column> EffectiveHealthColumns(int difficulty)
    {
        var columns = new List<Column>();
        for (int type = 0; type < EnemyEditorStats.DamageTypes.Length; type++)
        {
            int t = type;
            columns.Add(new Column
            {
                Label = EnemyEditorStats.DamageTypes[t].Label + " EH",
                Tooltip = $"Effective health against {EnemyEditorStats.DamageTypes[t].Label.ToLower()} damage\n{EnemyEditorStats.EffectiveHealthNote}",
                Cell = enemy => EffectiveHealthCell(enemy, difficulty, stats => (EnemyEditorStats.EffectiveHealth(stats, t), t)),
            });
        }
        columns.Add(new Column
        {
            Label = "Lowest EH",
            Tooltip = "The weakest damage type's effective health (hover a value for which)",
            Cell = enemy => EffectiveHealthCell(enemy, difficulty, EnemyEditorStats.LowestEffectiveHealth),
        });
        return columns;
    }

    static (string, Color, string)? EffectiveHealthCell(EnemyDefinition enemy, int difficulty, System.Func<StatBlock, (float Value, int Type)> effective)
    {
        var stats = enemy.StatsAt(difficulty);
        var (value, type) = effective(stats);
        float first = effective(enemy.StatsAt(1)).Value;
        return (value.ToString("0.#"), EnemyEditorStats.GrowthTint(first, value), EnemyEditorStats.EffectiveHealthTooltip(stats, type));
    }

    // The stats some listed enemy has (at base or per difficulty)
    static IEnumerable<Column> StatColumns(List<EnemyDefinition> enemies, int difficulty)
    {
        var allResistance = EnemyEditorStats.All.First(stat => stat.Field == nameof(StatBlock.AllResistance));
        return EnemyEditorStats.All
            .Where(stat => enemies.Any(enemy => EnemyEditorStats.Get(enemy.Stats, stat) != 0f || EnemyEditorStats.Get(enemy.StatsPerDifficulty, stat) != 0f))
            .Select(stat => new Column
            {
                Label = stat.Label,
                Tooltip = stat.Tooltip,
                Cell = enemy =>
                {
                    float first = EnemyEditorStats.Get(enemy.Stats, stat), per = EnemyEditorStats.Get(enemy.StatsPerDifficulty, stat);
                    if (first == 0f && per == 0f) return null;
                    float value = EnemyEditorStats.At(first, per, difficulty);
                    float allAt = EnemyEditorStats.At(EnemyEditorStats.Get(enemy.Stats, allResistance), EnemyEditorStats.Get(enemy.StatsPerDifficulty, allResistance), difficulty);
                    string tooltip = $"Base {EnemyEditorStats.Text(stat, first)}, per difficulty {EnemyEditorStats.Text(stat, per)}";
                    string effect = EnemyEditorStats.Effect(stat, value, allAt);
                    if (effect != null) tooltip += "\n" + effect;
                    return (EnemyEditorStats.Text(stat, value), EnemyEditorStats.GrowthTint(stat, first, value), tooltip);
                },
            });
    }
}
