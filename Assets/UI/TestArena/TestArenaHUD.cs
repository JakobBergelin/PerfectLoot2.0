using System.Collections.Generic;
using Enemies;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// TestArena's test panel, on the left edge and in that scene only: click an enemy's icon to spawn it SpawnDistance
/// meters in front of player 1 at the picked difficulty and count (game-ready enemies only), plus kill or clear them,
/// god mode, a resource refill, teleports to the test range's areas and slow motion (TestArenaTools). The host only,
/// as only the host spawns. While the mouse is over it, the game ignores the mouse.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public class TestArenaHUD : MonoBehaviour
{
    const string HiddenClass = "ta-body--hidden";
    const string OnClass = "ta-button--on";
    static readonly int[] Counts = { 1, 3, 5, 10 };
    static readonly float[] TimeScales = { 1f, 0.5f, 0.2f };

    [Tooltip("Every enemy; the panel lists the game-ready ones (EnemyDefinition.GameReady). TestRangeBuilder fills it")]
    public List<EnemyDefinition> Enemies = new List<EnemyDefinition>();
    [Tooltip("Meters in front of player 1 that enemies spawn")]
    public float SpawnDistance = 6f;
    [Tooltip("How far apart a group spawns")]
    public float GroupRadius = 2f;

    PanelRenderer _panelRenderer;
    bool _bound;
    int _boundVersion = -1;

    VisualElement _panel, _body;
    Label _difficultyLabel, _hovered;
    Button _godMode;
    readonly List<Button> _countButtons = new List<Button>();
    readonly List<Button> _timeButtons = new List<Button>();
    int _difficulty = 1, _count = 1;
    bool _collapsed;

    void OnEnable()
    {
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDisable()
    {
        _panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        _bound = false;
        MenuPanels.SetBlocking(this, false);
    }

    void OnDestroy()
    {
        // Back to normal outside the arena
        TestArenaTools.GodMode = false;
        Time.timeScale = 1f;
    }

    void Update()
    {
        TestArenaTools.KeepPlayersAlive();
        // Only the host spawns: someone else's game gets no panel
        if (_bound) _panel.style.display = NetSession.IsHost ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (_bound && version == _boundVersion) return;
        // The Panel Renderer's own container isn't part of the UXML; make it fill the screen
        root.style.position = Position.Absolute;
        root.style.left = 0;
        root.style.top = 0;
        root.style.right = 0;
        root.style.bottom = 0;
        root.pickingMode = PickingMode.Ignore;
        _bound = Bind(root);
        _boundVersion = version;
    }

    bool Bind(VisualElement root)
    {
        _panel = root.Q<VisualElement>("panel");
        _body = root.Q<VisualElement>("body");
        _difficultyLabel = root.Q<Label>("difficulty");
        _hovered = root.Q<Label>("hovered");
        _godMode = root.Q<Button>("godMode");
        var enemies = root.Q<VisualElement>("enemies");
        var counts = root.Q<VisualElement>("counts");
        var spots = root.Q<VisualElement>("spots");
        var times = root.Q<VisualElement>("times");
        if (_panel == null || _body == null || _difficultyLabel == null || _hovered == null || _godMode == null || enemies == null
            || counts == null || spots == null || times == null)
        {
            Debug.LogError("TestArenaHUD: TestArena.uxml is missing elements. Is it the Panel Renderer's Source Asset?", this);
            return false;
        }

        // The game leaves the mouse alone while it's over the panel
        _panel.RegisterCallback<PointerEnterEvent>(_ => MenuPanels.SetBlocking(this, true));
        _panel.RegisterCallback<PointerLeaveEvent>(_ => MenuPanels.SetBlocking(this, false));

        root.Q<Button>("collapse").clicked += () =>
        {
            _collapsed = !_collapsed;
            _body.EnableInClassList(HiddenClass, _collapsed);
            root.Q<Button>("collapse").text = _collapsed ? "+" : "–";
        };
        root.Q<Button>("difficultyDown").clicked += () => SetDifficulty(_difficulty - 1);
        root.Q<Button>("difficultyUp").clicked += () => SetDifficulty(_difficulty + 1);
        SetDifficulty(_difficulty);

        _countButtons.Clear();
        foreach (int count in Counts)
        {
            var button = NewButton(count.ToString(), () => SetCount(count));
            button.AddToClassList("ta-button--small");
            _countButtons.Add(button);
            counts.Add(button);
        }
        SetCount(_count);

        enemies.Clear();
        foreach (var definition in Enemies)
            if (definition != null && definition.GameReady) enemies.Add(NewEnemyTile(definition));

        root.Q<Button>("killAll").clicked += () => TestArenaTools.Hit(DamageType.Physical, overkill: 1000f, radius: 1000f, gameReadyOnly: true);
        root.Q<Button>("clear").clicked += () => TestArenaTools.ClearEnemies();
        _godMode.clicked += () => { TestArenaTools.GodMode = !TestArenaTools.GodMode; ShowGodMode(); };
        ShowGodMode();
        root.Q<Button>("refill").clicked += TestArenaTools.RefillResource;

        spots.Clear();
        foreach (var spot in TestArenaTools.Spots.Keys)
            spots.Add(NewButton(spot, () => TestArenaTools.Teleport(spot)));

        _timeButtons.Clear();
        foreach (float scale in TimeScales)
        {
            var button = NewButton($"{scale:0.#}×", () => SetTimeScale(scale));
            _timeButtons.Add(button);
            times.Add(button);
        }
        SetTimeScale(Time.timeScale);
        return true;
    }

    VisualElement NewEnemyTile(EnemyDefinition definition)
    {
        var tile = new VisualElement();
        tile.AddToClassList("ta-enemy");
        if (definition.Icon != null) tile.style.backgroundImage = new StyleBackground(definition.Icon);
        tile.RegisterCallback<PointerEnterEvent>(_ => _hovered.text = definition.DisplayName);
        tile.RegisterCallback<PointerLeaveEvent>(_ => _hovered.text = " ");
        tile.RegisterCallback<ClickEvent>(_ => Spawn(definition));
        return tile;
    }

    Button NewButton(string text, System.Action clicked)
    {
        var button = new Button(clicked) { text = text };
        button.AddToClassList("ta-button");
        return button;
    }

    void Spawn(EnemyDefinition definition)
    {
        var manager = EnemyManager.Instance;
        if (manager == null || TestArenaTools.Player() == Unity.Entities.Entity.Null) return;
        var position = TestArenaTools.AheadOfPlayer(SpawnDistance);
        if (_count == 1) manager.Spawn(definition, position, difficulty: _difficulty);
        else manager.SpawnGroup(definition, position, _count, GroupRadius, difficulty: _difficulty);
    }

    void SetDifficulty(int difficulty)
    {
        _difficulty = Mathf.Clamp(difficulty, 1, 99);
        _difficultyLabel.text = _difficulty.ToString();
    }

    void SetCount(int count)
    {
        _count = count;
        for (int i = 0; i < Counts.Length; i++) _countButtons[i].EnableInClassList(OnClass, Counts[i] == count);
    }

    void SetTimeScale(float scale)
    {
        Time.timeScale = scale;
        for (int i = 0; i < TimeScales.Length; i++) _timeButtons[i].EnableInClassList(OnClass, Mathf.Approximately(TimeScales[i], scale));
    }

    void ShowGodMode() => _godMode.EnableInClassList(OnClass, TestArenaTools.GodMode);
}
