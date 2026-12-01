using System;
using System.Collections.Generic;
using System.Linq;
using Passives;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Passives panel, toggled with the Passives action (P). On top: the three passive slots (each opens at a level), then
/// the class passive and the resource, which are always on. Below: every passive the character can pick, in three grids
/// (its class's own, its resource's own, everyone's), and a card for the highlighted one. In town and at difficulty 1
/// (GameArea.CanChangeLoadout) clicking a passive puts it in the target slot (gold border; click a slot to choose it), and
/// clicking an equipped passive takes it out. Elsewhere it's look-only. One for both players, like the Skills panel:
/// whoever opens it has it until they close it.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public class PassivesPanelHUD : MonoBehaviour
{
    const string ToggleAction = "Player/Passives";
    const string HiddenClass = "passives-panel-root--hidden";
    const string TownHint = "Click a slot to fill it, then a passive · Click an equipped passive to remove it · P to close";
    const string LookOnlyHint = "Change passives in town or at difficulty 1 · P to close";
    const string GamepadTownHint = "A Choose · LB/RB Panels · B Close";
    const string GamepadLookOnlyHint = "Change passives in town or at difficulty 1 · LB/RB Panels · B Close";

    // The player who has it open (or had it last)
    int _owner;
    readonly Action<object>[] _openChanged = new Action<object>[GameInput.MaxPlayers];

    PlayerMenus Menus => MenuPanels.For(_owner);
    PlayerNav Nav => UiNav.For(_owner);
    PassiveSkillManager Manager => PassiveSkillManager.For(_owner);

    class SlotView
    {
        public VisualElement Element, Icon;
        public Label Name, Sub;
    }

    class TileView
    {
        public PassiveSkill Passive;
        public VisualElement Element;
        public Label Badge;
    }

    PanelRenderer _panelRenderer;
    bool _bound;
    int _boundVersion = -1;
    bool _open;

    VisualElement _root, _panel, _slotsContainer, _alwaysContainer;
    ScrollView _groups;
    VisualElement _detailIcon;
    Label _detailName, _detailTag, _detailText, _detailAction, _hint;
    readonly List<SlotView> _slots = new List<SlotView>();
    SlotView _classPassive, _resource;
    readonly List<TileView> _tiles = new List<TileView>();

    int _target;                // The slot the next picked passive goes in
    ScriptableObject _shown;    // On the detail card
    string _shownState;         // What the slots and tiles last showed, to redraw only on change
    string _gridState;          // Which passives the grids were made for

    void Awake()
    {
        if (GameInput.Actions.asset.FindAction(ToggleAction) == null)
            Debug.LogWarning("PassivesPanelHUD: no Player/Passives input action. Reimport InputSystem_Actions.inputactions.", this);
    }

    void OnEnable()
    {
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
        for (int i = 0; i < GameInput.MaxPlayers; i++)
        {
            int player = i;
            _openChanged[i] = openPanel => OnMenuOpenChanged(player, openPanel);
            MenuPanels.For(i).OpenChanged += _openChanged[i];
            MenuPanels.For(i).AddTab(this, MenuTab.Passives, open => SetOpenBy(player, open));
        }
    }

    void OnDisable()
    {
        for (int i = 0; i < GameInput.MaxPlayers; i++)
        {
            MenuPanels.For(i).RemoveTab(this);
            MenuPanels.For(i).OpenChanged -= _openChanged[i];
        }
        if (_open) SetOpen(false);
        _panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        _bound = false;
        _boundVersion = -1;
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

        _bound = Bind(root);
        _boundVersion = version;
        if (_bound) SetOpen(_open);
    }

    bool Bind(VisualElement root)
    {
        _root = root.Q<VisualElement>("passivesPanelRoot");
        _panel = root.Q<VisualElement>("panel");
        _slotsContainer = root.Q<VisualElement>("slots");
        _alwaysContainer = root.Q<VisualElement>("always");
        _groups = root.Q<ScrollView>("groups");
        _detailIcon = root.Q<VisualElement>("detailIcon");
        _detailName = root.Q<Label>("detailName");
        _detailTag = root.Q<Label>("detailTag");
        _detailText = root.Q<Label>("detailText");
        _detailAction = root.Q<Label>("detailAction");
        _hint = root.Q<Label>("hint");
        if (_root == null || _panel == null || _slotsContainer == null || _alwaysContainer == null || _groups == null || _detailIcon == null ||
            _detailName == null || _detailTag == null || _detailText == null || _detailAction == null || _hint == null)
        {
            Debug.LogError("PassivesPanelHUD: PassivesPanel.uxml is missing elements. Is it the Panel Renderer's Source Asset?", this);
            return false;
        }

        UiNav.Register(_root);
        BuildSlots();
        _gridState = null;
        _shownState = null;
        return true;
    }

    void Update()
    {
        // Any player's toggle
        for (int i = 0; i < GameInput.PlayerCount; i++)
            if (MenuPanels.For(i).TogglePressed(GameInput.For(i).Actions.asset.FindAction(ToggleAction)))
                SetOpenBy(i, !_open);

        if (!_bound || !_open) return;

        if (Menus.BackPressed && !Menus.IsTyping)
        {
            SetOpen(false);
            return;
        }

        bool canChange = GameArea.CanChangeLoadout;
        bool gamepad = Nav.UsingGamepad;
        _hint.text = canChange ? (gamepad ? GamepadTownHint : TownHint) : (gamepad ? GamepadLookOnlyHint : LookOnlyHint);

        BuildGridsIfChanged();
        Refresh();
    }

    // Another of its owner's menu panels opened: close this one
    void OnMenuOpenChanged(int player, object openPanel)
    {
        if (_open && player == _owner && openPanel != null && !ReferenceEquals(openPanel, this)) SetOpen(false);
    }

    // A player opens or closes it; while one has it open, the other can't
    void SetOpenBy(int player, bool open)
    {
        if (_open && player != _owner) return;
        if (open && player != _owner)
        {
            _owner = player;
            _gridState = null;
            _shownState = null;
        }
        SetOpen(open);
    }

    void SetOpen(bool open)
    {
        _open = open;
        Menus.SetOpen(this, open);
        if (!_bound) return;
        _root.EnableInClassList(HiddenClass, !open);
        if (open) Nav.Register(_root);
        Nav.SetScope(this, _panel, open);
        if (!open) return;

        _target = FirstEmptySlot();
        BuildGridsIfChanged();
        _shownState = null;
        Refresh();
        // A controller starts on the target slot's passive, else the first passive
        var start = _tiles.FirstOrDefault(tile => tile.Passive == Slot(_target)?.EquippedPassive) ?? _tiles.FirstOrDefault();
        ShowDetail(start?.Passive);
        if (start != null) Nav.Focus(start.Element);
    }

    // ---------- Slots ----------

    PassiveSkillSlot Slot(int index)
    {
        var manager = Manager;
        if (manager == null) return null;
        return index switch { 0 => manager.Slot1, 1 => manager.Slot2, _ => manager.Slot3 };
    }

    bool IsOpenSlot(int index) => Manager != null && Manager.IsUnlocked(index) && Slot(index) != null;

    // The first open slot without a passive, else the first open one
    int FirstEmptySlot()
    {
        for (int i = 0; i < 3; i++)
            if (IsOpenSlot(i) && Slot(i).IsEmpty) return i;
        return 0;
    }

    void BuildSlots()
    {
        _slotsContainer.Clear();
        _alwaysContainer.Clear();
        _slots.Clear();
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var view = NewSlot(_slotsContainer);
            Action click = () => ClickSlot(index);
            view.Element.RegisterCallback<ClickEvent>(_ => click());
            UiNav.Clickable(view.Element, click);
            UiNav.Hover(view.Element, () => ShowDetail(IsOpenSlot(index) ? Slot(index)?.EquippedPassive : null), () => { });
            _slots.Add(view);
        }

        _classPassive = NewSlot(_alwaysContainer);
        _classPassive.Element.AddToClassList("pp-slot--always");
        UiNav.Hover(_classPassive.Element, () => ShowDetail(ClassPassive), () => { });
        _resource = NewSlot(_alwaysContainer);
        _resource.Element.AddToClassList("pp-slot--always");
        UiNav.Hover(_resource.Element, () => ShowDetail(Resource), () => { });
    }

    static SlotView NewSlot(VisualElement container)
    {
        var view = new SlotView { Element = new VisualElement() };
        view.Element.AddToClassList("pp-slot");
        view.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
        view.Icon.AddToClassList("pp-slot__icon");
        view.Name = new Label { pickingMode = PickingMode.Ignore };
        view.Name.AddToClassList("pp-slot__name");
        view.Sub = new Label { pickingMode = PickingMode.Ignore };
        view.Sub.AddToClassList("pp-slot__sub");
        view.Element.Add(view.Icon);
        view.Element.Add(view.Name);
        view.Element.Add(view.Sub);
        container.Add(view.Element);
        return view;
    }

    PassiveSkill ClassPassive
    {
        get
        {
            var characters = CharacterManager.For(_owner);
            return characters != null && characters.Class != null ? characters.Class.ClassPassive : null;
        }
    }

    Characters.ResourceDefinition Resource => CharacterManager.For(_owner) != null ? CharacterManager.For(_owner).Resource : null;

    // A slot clicked: it becomes the target. Clicking the target again empties it.
    void ClickSlot(int index)
    {
        if (!GameArea.CanChangeLoadout || !IsOpenSlot(index)) return;
        if (_target == index && !Slot(index).IsEmpty) Slot(index).UnequipPassive();
        _target = index;
        _shownState = null;
    }

    // ---------- Grids ----------

    // The grids again when the character (class, resource) or the passives it can pick changed
    void BuildGridsIfChanged()
    {
        var manager = Manager;
        var pool = manager != null ? manager.SelectablePassives.ToList() : new List<PassiveSkill>();
        string state = (manager != null ? $"{manager.CharacterClass}/{manager.CharacterResource}/" : "") + string.Join(",", pool.Select(passive => (int)passive.Type));
        if (state == _gridState) return;
        _gridState = state;
        _shownState = null;

        _groups.Clear();
        _tiles.Clear();
        if (manager == null) return;
        AddGroup($"{Spaced(manager.CharacterClass.ToString())} only", "pp-group--class", pool.Where(passive => passive.Class != ClassType.None));
        AddGroup($"{manager.CharacterResource} only", "pp-group--resource", pool.Where(passive => passive.Class == ClassType.None && passive.Resource != ResourceType.None));
        AddGroup("Everyone", null, pool.Where(passive => passive.Class == ClassType.None && passive.Resource == ResourceType.None));
    }

    void AddGroup(string title, string styleClass, IEnumerable<PassiveSkill> passives)
    {
        var list = passives.OrderBy(NameOf).ToList();
        if (list.Count == 0) return;

        var group = new VisualElement();
        group.AddToClassList("pp-group");
        if (styleClass != null) group.AddToClassList(styleClass);
        var label = new Label(title) { pickingMode = PickingMode.Ignore };
        label.AddToClassList("pp-group__title");
        var grid = new VisualElement();
        grid.AddToClassList("pp-grid");
        group.Add(label);
        group.Add(grid);
        _groups.Add(group);

        foreach (var passive in list)
        {
            var tile = new TileView { Passive = passive, Element = new VisualElement() };
            tile.Element.AddToClassList("pp-tile");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("pp-tile__icon");
            if (passive.Icon != null) icon.style.backgroundImage = new StyleBackground(passive.Icon);
            var name = new Label(NameOf(passive)) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("pp-tile__name");
            tile.Badge = new Label { pickingMode = PickingMode.Ignore };
            tile.Badge.AddToClassList("pp-tile__badge");
            tile.Element.Add(icon);
            tile.Element.Add(name);
            tile.Element.Add(tile.Badge);

            Action click = () => ClickPassive(passive);
            tile.Element.RegisterCallback<ClickEvent>(_ => click());
            UiNav.Clickable(tile.Element, click);
            UiNav.Hover(tile.Element, () => ShowDetail(passive), () => { });
            grid.Add(tile.Element);
            _tiles.Add(tile);
        }
    }

    // A passive clicked: out of its slot when equipped, else into the target slot (then the target moves to the next empty one)
    void ClickPassive(PassiveSkill passive)
    {
        if (!GameArea.CanChangeLoadout) return;
        int equipped = SlotOf(passive);
        if (equipped >= 0)
        {
            Slot(equipped).UnequipPassive();
            _target = equipped;
        }
        else if (IsOpenSlot(_target))
        {
            Slot(_target).EquipPassive(passive);
            _target = FirstEmptySlot();
        }
        _shownState = null;
        ShowDetail(passive);
    }

    // The open slot it's in, or -1
    int SlotOf(PassiveSkill passive)
    {
        for (int i = 0; i < 3; i++)
            if (IsOpenSlot(i) && Slot(i).EquippedPassive == passive) return i;
        return -1;
    }

    // ---------- Refresh ----------

    void Refresh()
    {
        var manager = Manager;
        string state = $"{_target}|{(manager != null ? string.Join(",", Enumerable.Range(0, 3).Select(i => $"{IsOpenSlot(i)}:{Slot(i)?.EquippedPassive?.Type}")) : "")}|{ClassPassive?.name}|{Resource?.name}|{GameArea.CanChangeLoadout}";
        if (state == _shownState) return;
        _shownState = state;

        for (int i = 0; i < _slots.Count; i++)
        {
            var view = _slots[i];
            bool open = IsOpenSlot(i);
            var passive = open ? Slot(i).EquippedPassive : null;
            view.Name.text = !open ? "Locked" : passive != null ? NameOf(passive) : "Empty";
            view.Sub.text = open ? $"Slot {i + 1}" : $"Unlocks at level {PassiveSkillManager.SlotUnlockLevels[i]}";
            SetIcon(view.Icon, passive != null ? passive.Icon : null);
            view.Element.EnableInClassList("pp-slot--locked", !open);
            view.Element.EnableInClassList("pp-slot--target", open && i == _target && GameArea.CanChangeLoadout);
        }

        var classPassive = ClassPassive;
        _classPassive.Element.style.display = classPassive != null ? DisplayStyle.Flex : DisplayStyle.None;
        _classPassive.Name.text = classPassive != null ? NameOf(classPassive) : "";
        _classPassive.Sub.text = "Class";
        SetIcon(_classPassive.Icon, classPassive != null ? classPassive.Icon : null);

        var resource = Resource;
        _resource.Element.style.display = resource != null ? DisplayStyle.Flex : DisplayStyle.None;
        _resource.Name.text = resource != null ? (string.IsNullOrEmpty(resource.Name) ? resource.name : resource.Name) : "";
        _resource.Sub.text = "Resource";
        SetIcon(_resource.Icon, resource != null ? resource.Icon : null);
        // No icon: a disc in its bar colour
        _resource.Icon.style.backgroundColor = resource != null && resource.Icon == null ? ResourceColors.Of(resource.Type) : new StyleColor(StyleKeyword.Null);

        foreach (var tile in _tiles)
        {
            int slot = SlotOf(tile.Passive);
            tile.Element.EnableInClassList("pp-tile--equipped", slot >= 0);
            tile.Badge.text = slot >= 0 ? (slot + 1).ToString() : "";
        }
        ShowDetail(_shown);
    }

    static void SetIcon(VisualElement element, Sprite icon) =>
        element.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);

    // ---------- Detail card ----------

    void ShowDetail(ScriptableObject shown)
    {
        _shown = shown;
        if (!_bound) return;
        string name = "", tag = "", text = "", action = "";
        Sprite icon = null;
        switch (shown)
        {
            case PassiveSkill passive when passive == ClassPassive:
                name = NameOf(passive);
                icon = passive.Icon;
                tag = "Class passive · always on";
                text = passive.Description;
                break;
            case PassiveSkill passive:
                name = NameOf(passive);
                icon = passive.Icon;
                tag = passive.Class != ClassType.None ? $"{Spaced(passive.Class.ToString())} only"
                    : passive.Resource != ResourceType.None ? $"{passive.Resource} only" : "Any character";
                text = passive.Description;
                action = ActionText(passive);
                break;
            case Characters.ResourceDefinition resource:
                name = string.IsNullOrEmpty(resource.Name) ? resource.name : resource.Name;
                icon = resource.Icon;
                tag = "Resource";
                text = string.IsNullOrWhiteSpace(resource.Description) ? resource.Explanation : resource.Description + "\n\n" + resource.Explanation;
                break;
        }
        _detailName.text = name;
        _detailTag.text = tag;
        _detailText.text = text;
        _detailAction.text = action;
        SetIcon(_detailIcon, icon);
        _detailIcon.style.visibility = shown != null ? Visibility.Visible : Visibility.Hidden;
    }

    string ActionText(PassiveSkill passive)
    {
        if (!GameArea.CanChangeLoadout) return "";
        string press = Nav.UsingGamepad ? "Press A" : "Click";
        int slot = SlotOf(passive);
        if (slot >= 0) return $"In slot {slot + 1} · {press} to remove it";
        return IsOpenSlot(_target) ? $"{press} to put it in slot {_target + 1}" : "No open slot yet";
    }

    static string NameOf(PassiveSkill passive) => string.IsNullOrEmpty(passive.Name) ? passive.name : passive.Name;

    static string Spaced(string text) => ItemText.SplitWords(text);
}
