using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Enemies;
using EnemySkills;
using LevelGeneration;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Enemy Editor: every EnemyDefinition in one place. Enemies tab: filterable list + the selected enemy's stats
/// (base and per difficulty, editable) with what they come to at each difficulty, its skills' hits and its unlocks.
/// Table tab: every listed enemy's stats side by side at one difficulty. Cells are tinted by how much a stat has grown
/// since difficulty 1, so each enemy's theme stands out.
/// </summary>
public class EnemyEditorWindow : EditorWindow
{
    const float ListWidth = 240f;
    const float RowHeight = 36f;
    const float LabelWidth = 112f;
    const float FieldWidth = 64f;
    const float CellWidth = 56f;
    const float LineHeight = 18f;
    static readonly string[] Tabs = { "Enemies", "Table" };

    [SerializeField] int _tab;
    [SerializeField] string _search = "";
    [SerializeField] int _setFilter;            // 0 = all enemies, else 1 + index into _sets
    [SerializeField] int _difficulties = 10;    // Columns shown on the Enemies tab
    [SerializeField] int _tableDifficulty = 5;
    [SerializeField] bool _tableShowStats = true;   // Table: the stats next to the effective health
    [SerializeField] string _selectedGuid;
    Vector2 _listScroll, _detailScroll;

    List<EnemyDefinition> _enemies = new List<EnemyDefinition>();
    List<LevelPlacementSet> _sets = new List<LevelPlacementSet>();
    readonly EnemyTableView _table = new EnemyTableView();
    EnemyDefinition _selected;
    SerializedObject _serialized;

    [MenuItem("Tools/Enemy Editor")]
    static void Open() => GetWindow<EnemyEditorWindow>("Enemy Editor").minSize = new Vector2(820, 420);

    void OnEnable()
    {
        Refresh();
        Undo.undoRedoPerformed += OnUndoRedo;
    }

    void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

    void OnProjectChange() => Refresh();

    void OnUndoRedo()
    {
        _serialized?.Update();
        Repaint();
    }

    void Refresh()
    {
        _enemies = AssetDatabase.FindAssets("t:EnemyDefinition")
            .Select(guid => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(enemy => enemy != null)
            .OrderBy(enemy => enemy.DisplayName)
            .ToList();
        _sets = AssetDatabase.FindAssets("t:LevelPlacementSet")
            .Select(guid => AssetDatabase.LoadAssetAtPath<LevelPlacementSet>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(set => set != null)
            .OrderBy(set => set.name)
            .ToList();
        if (_setFilter > _sets.Count) _setFilter = 0;

        var selected = string.IsNullOrEmpty(_selectedGuid) ? null
            : AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(_selectedGuid));
        Select(selected != null ? selected : _enemies.FirstOrDefault());
        Repaint();
    }

    void Select(EnemyDefinition enemy)
    {
        _selected = enemy;
        _serialized = enemy != null ? new SerializedObject(enemy) : null;
        _selectedGuid = enemy != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(enemy)) : null;
        GUI.FocusControl(null);
    }

    // The enemies the search and the placement set filter let through
    IEnumerable<EnemyDefinition> Filtered()
    {
        HashSet<EnemyDefinition> inSet = null;
        if (_setFilter > 0)
            inSet = new HashSet<EnemyDefinition>(_sets[_setFilter - 1].Rules
                .Where(rule => rule != null && rule.Kind == PlacementKind.EnemySpawner)
                .SelectMany(rule => rule.Groups).Where(group => group != null)
                .SelectMany(group => group.Enemies).Where(entry => entry?.Definition != null)
                .Select(entry => entry.Definition));
        return _enemies.Where(enemy =>
            (inSet == null || inSet.Contains(enemy)) &&
            (string.IsNullOrEmpty(_search) || enemy.DisplayName.IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) >= 0));
    }

    // ---------- Layout ----------

    void OnGUI()
    {
        DrawToolbar();
        if (_tab == 0)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(ListWidth))) DrawList();
                var line = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandHeight(true), GUILayout.Width(1));
                EditorGUI.DrawRect(line, new Color(0, 0, 0, 0.35f));
                using (new EditorGUILayout.VerticalScope()) DrawDetail();
            }
        }
        else
        {
            var clicked = _table.Draw(Filtered().ToList(), _tableDifficulty, _tableShowStats);
            if (clicked != null)
            {
                Select(clicked);
                _tab = 0;
            }
        }
    }

    void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            _tab = GUILayout.Toolbar(_tab, Tabs, EditorStyles.toolbarButton, GUILayout.Width(140));
            GUILayout.Space(8);
            _search = GUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(150));
            var setNames = new[] { "All enemies" }.Concat(_sets.Select(set => "In " + set.name)).ToArray();
            _setFilter = EditorGUILayout.Popup(_setFilter, setNames, EditorStyles.toolbarPopup, GUILayout.Width(200));
            GUILayout.Space(8);
            if (_tab == 0)
            {
                GUILayout.Label("Difficulties", EditorStyles.miniLabel, GUILayout.Width(62));
                _difficulties = EditorGUILayout.IntSlider(_difficulties, 2, 20, GUILayout.Width(160));
            }
            else
            {
                GUILayout.Label("Difficulty", EditorStyles.miniLabel, GUILayout.Width(52));
                _tableDifficulty = EditorGUILayout.IntSlider(_tableDifficulty, 1, 20, GUILayout.Width(160));
                GUILayout.Space(8);
                _tableShowStats = GUILayout.Toggle(_tableShowStats, "Show stats", EditorStyles.toolbarButton, GUILayout.Width(76));
            }
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(_selected == null))
                if (GUILayout.Button("Select Asset", EditorStyles.toolbarButton, GUILayout.Width(80)))
                {
                    Selection.activeObject = _selected;
                    EditorGUIUtility.PingObject(_selected);
                }
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60))) Refresh();
        }
    }

    // ---------- List ----------

    void DrawList()
    {
        _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
        foreach (var enemy in Filtered()) DrawListRow(enemy);
        EditorGUILayout.EndScrollView();
    }

    void DrawListRow(EnemyDefinition enemy)
    {
        var rect = GUILayoutUtility.GetRect(0, RowHeight, GUILayout.ExpandWidth(true));
        if (enemy == _selected) EditorGUI.DrawRect(rect, new Color(0.24f, 0.48f, 0.9f, 0.35f));
        else if (rect.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(rect, new Color(1, 1, 1, 0.05f));

        IconPreviewEditor.DrawIcon(new Rect(rect.x + 4, rect.y + 3, RowHeight - 6, RowHeight - 6), enemy.Icon, AssetPreview.GetMiniThumbnail(enemy), null);
        float textX = rect.x + RowHeight + 4;
        GUI.Label(new Rect(textX, rect.y + 2, rect.width - RowHeight - 8, 18), enemy.DisplayName, EditorStyles.boldLabel);
        GUI.Label(new Rect(textX, rect.y + 18, rect.width - RowHeight - 8, 16), Themes(enemy), EditorStyles.miniLabel);

        if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
        {
            Select(enemy);
            Event.current.Use();
        }
    }

    // The stats that grow most from difficulty 1 to 5, for the list: a quick read of the enemy's theme
    static string Themes(EnemyDefinition enemy)
    {
        var grown = EnemyEditorStats.All
            .Select(stat => (stat, first: EnemyEditorStats.Get(enemy.Stats, stat) + stat.Baseline, per: EnemyEditorStats.Get(enemy.StatsPerDifficulty, stat)))
            .Where(s => s.per != 0f)
            .Select(s => (s.stat, ratio: Mathf.Abs(s.first) > 0.0001f ? Mathf.Abs((s.first + 4f * s.per) / s.first) : 8f))
            .OrderByDescending(s => s.ratio)
            .Take(2)
            .Select(s => s.stat.Label)
            .ToList();
        return grown.Count == 0 ? "doesn't grow" : "grows: " + string.Join(", ", grown);
    }

    // ---------- Detail ----------

    void DrawDetail()
    {
        if (_selected == null || _serialized == null || _serialized.targetObject == null)
        {
            EditorGUILayout.HelpBox("Select an enemy on the left.", MessageType.Info);
            return;
        }

        _serialized.Update();
        _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
        EditorGUI.BeginChangeCheck();

        DrawHeader();
        EditorGUILayout.Space(6);
        DrawStatGrid();
        EditorGUILayout.Space(10);
        DrawSkills();
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Passives", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(_selected.Passives.Count == 0 ? "none" : string.Join(", ", _selected.Passives.Where(p => p != null).Select(p => p.name)),
                                   EditorStyles.wordWrappedLabel);
        EditorGUILayout.Space(6);
        EditorGUILayout.PropertyField(_serialized.FindProperty(nameof(EnemyDefinition.Unlocks)), new GUIContent("Unlocks (skills and passives from a difficulty on)"), true);

        if (EditorGUI.EndChangeCheck()) _serialized.ApplyModifiedProperties();
        EditorGUILayout.EndScrollView();
    }

    void DrawHeader()
    {
        var rect = GUILayoutUtility.GetRect(0, 64, GUILayout.ExpandWidth(true));
        IconPreviewEditor.DrawIcon(new Rect(rect.x + 4, rect.y + 2, 60, 60), _selected.Icon, AssetPreview.GetMiniThumbnail(_selected), null);
        var title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 18 };
        GUI.Label(new Rect(rect.x + 72, rect.y + 4, rect.width - 80, 26), _selected.DisplayName, title);
        GUI.Label(new Rect(rect.x + 72, rect.y + 32, rect.width - 80, 16),
                  $"{_selected.BodyType} · {(_selected.GameReady ? "game ready" : "not game ready")} · {AssetDatabase.GetAssetPath(_selected)}",
                  EditorStyles.miniLabel);
        EditorGUILayout.PropertyField(_serialized.FindProperty(nameof(EnemyDefinition.Name)));
    }

    // One row per stat: base and per difficulty (editable), then the value at each difficulty, tinted by its growth
    void DrawStatGrid()
    {
        EditorGUILayout.LabelField("Stats", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Base and Per difficulty are the asset's values (a difficulty adds Per difficulty once for each step " +
                                   "above 1). Hover a value for what it does; tint: warm = grown since difficulty 1, cool = shrunk.",
                                   EditorStyles.wordWrappedMiniLabel);

        var center = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
        var header = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
        float width = LabelWidth + 2 * FieldWidth + _difficulties * CellWidth + 8;

        var row = GUILayoutUtility.GetRect(width, LineHeight, GUILayout.ExpandWidth(false));
        GUI.Label(new Rect(row.x + LabelWidth, row.y, FieldWidth, LineHeight), "Base", header);
        GUI.Label(new Rect(row.x + LabelWidth + FieldWidth, row.y, FieldWidth, LineHeight), "Per diff.", header);
        for (int d = 1; d <= _difficulties; d++)
            GUI.Label(new Rect(Cell(row, d).x, row.y, CellWidth, LineHeight), d.ToString(), header);

        var stats = _serialized.FindProperty(nameof(EnemyDefinition.Stats));
        var perDifficulty = _serialized.FindProperty(nameof(EnemyDefinition.StatsPerDifficulty));
        var allResistance = EnemyEditorStats.All.First(stat => stat.Field == nameof(StatBlock.AllResistance));
        for (int i = 0; i < EnemyEditorStats.All.Length; i++)
        {
            var stat = EnemyEditorStats.All[i];
            var baseProperty = stats.FindPropertyRelative(stat.Field);
            var perProperty = perDifficulty.FindPropertyRelative(stat.Field);
            row = GUILayoutUtility.GetRect(width, LineHeight + 2, GUILayout.ExpandWidth(false));
            if (i % 2 == 1) EditorGUI.DrawRect(row, new Color(1, 1, 1, 0.03f));

            GUI.Label(new Rect(row.x, row.y, LabelWidth, LineHeight), new GUIContent(stat.Label, stat.Tooltip));
            EditorGUI.PropertyField(new Rect(row.x + LabelWidth, row.y + 1, FieldWidth - 4, LineHeight - 2), baseProperty, GUIContent.none);
            EditorGUI.PropertyField(new Rect(row.x + LabelWidth + FieldWidth, row.y + 1, FieldWidth - 4, LineHeight - 2), perProperty, GUIContent.none);

            float first = Number(baseProperty), per = Number(perProperty);
            float allFirst = Number(stats.FindPropertyRelative(allResistance.Field));
            float allPer = Number(perDifficulty.FindPropertyRelative(allResistance.Field));
            for (int d = 1; d <= _difficulties; d++)
            {
                float value = EnemyEditorStats.At(first, per, d);
                var cell = Cell(row, d);
                var tint = EnemyEditorStats.GrowthTint(stat, first, value);
                if (tint.a > 0f) EditorGUI.DrawRect(new Rect(cell.x + 1, cell.y + 1, cell.width - 2, cell.height - 2), tint);
                string effect = EnemyEditorStats.Effect(stat, value, EnemyEditorStats.At(allFirst, allPer, d));
                GUI.Label(cell, new GUIContent(EnemyEditorStats.Text(stat, value), effect ?? $"{stat.Label} at difficulty {d}"), center);
            }
        }

        EditorGUILayout.Space(8);
        DrawEffectiveHealth(width, center);
    }

    // The damage of each type it takes to kill at each difficulty (health through armor or resistance, and dodge), and the
    // weakest of them: the rows to compare between enemies
    void DrawEffectiveHealth(float width, GUIStyle center)
    {
        EditorGUILayout.LabelField(new GUIContent("Effective health", EnemyEditorStats.EffectiveHealthNote), EditorStyles.boldLabel);
        var atDifficulty = Enumerable.Range(1, _difficulties).Select(d => _selected.StatsAt(d)).ToList();
        int types = EnemyEditorStats.DamageTypes.Length;
        for (int type = 0; type <= types; type++)    // The last row is the lowest
        {
            bool lowest = type == types;
            var row = GUILayoutUtility.GetRect(width, LineHeight + 2, GUILayout.ExpandWidth(false));
            if (lowest) EditorGUI.DrawRect(new Rect(row.x, row.y, width, 1), new Color(0, 0, 0, 0.4f));
            else if (type % 2 == 1) EditorGUI.DrawRect(row, new Color(1, 1, 1, 0.03f));
            string label = lowest ? "Lowest" : EnemyEditorStats.DamageTypes[type].Label;
            string tooltip = lowest ? "The weakest damage type's effective health (hover a value for which)"
                                    : $"The {label.ToLower()} damage it takes to kill: Health / (1 - mitigation) / (1 - dodge)";
            GUI.Label(new Rect(row.x, row.y, LabelWidth + 2 * FieldWidth, LineHeight), new GUIContent(label, tooltip),
                      lowest ? EditorStyles.miniBoldLabel : EditorStyles.label);

            float first = 0f;
            for (int d = 1; d <= _difficulties; d++)
            {
                var stats = atDifficulty[d - 1];
                var (value, valueType) = lowest ? EnemyEditorStats.LowestEffectiveHealth(stats) : (EnemyEditorStats.EffectiveHealth(stats, type), type);
                if (d == 1) first = value;
                var cell = Cell(row, d);
                var tint = EnemyEditorStats.GrowthTint(first, value);
                if (tint.a > 0f) EditorGUI.DrawRect(new Rect(cell.x + 1, cell.y + 1, cell.width - 2, cell.height - 2), tint);
                GUI.Label(cell, new GUIContent(value.ToString("0.#"), $"Difficulty {d} · " + EnemyEditorStats.EffectiveHealthTooltip(stats, valueType)), center);
            }
        }
    }

    static Rect Cell(Rect row, int difficulty) =>
        new Rect(row.x + LabelWidth + 2 * FieldWidth + (difficulty - 1) * CellWidth, row.y, CellWidth, LineHeight);

    static float Number(SerializedProperty property) =>
        property.propertyType == SerializedPropertyType.Integer ? property.intValue : property.floatValue;

    // Each skill it uses at some difficulty, with its hit's damage there (the skill's Damage × Damage %); blank where it
    // doesn't have the skill (an unlock replaces it, or hasn't come yet)
    void DrawSkills()
    {
        EditorGUILayout.LabelField("Skills: damage per hit", EditorStyles.boldLabel);
        var center = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
        float width = LabelWidth + 2 * FieldWidth + _difficulties * CellWidth + 8;
        var damage = EnemyEditorStats.All.First(stat => stat.Field == nameof(StatBlock.Damage));
        float damageFirst = EnemyEditorStats.Get(_selected.Stats, damage), damagePer = EnemyEditorStats.Get(_selected.StatsPerDifficulty, damage);

        var rows = new List<(string Label, string Tooltip, System.Func<int, float?> Hit)>();
        if (_selected.BodyType == BodyType.Swarm)
            rows.Add(("Melee (swarm)", "Melee Damage", d => _selected.MeleeDamage));
        var skills = Enumerable.Range(1, _difficulties).SelectMany(d => _selected.SkillsAt(d)).Where(skill => skill != null).Distinct().ToList();
        foreach (var skill in skills)
        {
            var field = skill.GetType().GetField("Damage", BindingFlags.Public | BindingFlags.Instance);
            bool hasDamage = field != null && field.FieldType == typeof(float);
            var captured = skill;
            rows.Add((skill.name, hasDamage ? $"{skill.GetType().Name}.Damage = {field.GetValue(skill)}" : "No Damage field (it doesn't hit, or hits another way)",
                      d => _selected.SkillsAt(d).Contains(captured) ? (hasDamage ? (float)field.GetValue(captured) : float.NaN) : (float?)null));
        }
        if (rows.Count == 0)
        {
            EditorGUILayout.LabelField("No skills.", EditorStyles.miniLabel);
            return;
        }

        foreach (var (label, tooltip, hit) in rows)
        {
            var row = GUILayoutUtility.GetRect(width, LineHeight + 2, GUILayout.ExpandWidth(false));
            GUI.Label(new Rect(row.x, row.y, LabelWidth + 2 * FieldWidth, LineHeight), new GUIContent(label, tooltip));
            for (int d = 1; d <= _difficulties; d++)
            {
                float? value = hit(d);
                if (value == null) continue;
                string text = float.IsNaN(value.Value) ? "–" : (value.Value * (1f + EnemyEditorStats.At(damageFirst, damagePer, d))).ToString("0.##");
                GUI.Label(Cell(row, d), text, center);
            }
        }
    }
}
