using System;
using System.Collections.Generic;
using System.Linq;
using ActiveSkills;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Mathematics;
using UnityEngine.UIElements;

/// <summary>
/// Skills panel toggled with the Skills action (K), over the whole screen: the active skill slots on the left, the skill
/// wheel (ActiveSkillPicker: every skill by its requirements, equipped ones with their slot's key) in the middle and the
/// highlighted skill's card on the right. In town and at difficulty 1 (GameArea.CanChangeLoadout), clicking a skill and then a slot (or pressing
/// that slot's key) equips it there, swapping with the slot that had it. Passives have their own panel (PassivesPanelHUD).
/// Skills new to the character have a green "New" badge until the panel closes. Elsewhere it's look-only. Filter chips over it dim the wheel's skills that
/// don't match: Show (All, Available, Equipped), Element (any of the chosen), Type (all of the chosen tags) and a name
/// search; they reset to Available each time it opens. One for both players: whoever opens it has it (their
/// buttons, focus and skills) until they close it; the other player can't open it meanwhile.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public class SkillsPanelHUD : MonoBehaviour
{
    // The player who has it open (or had it last)
    int _owner;
    readonly Action<object>[] _openChanged = new Action<object>[GameInput.MaxPlayers];

    PlayerMenus Menus => MenuPanels.For(_owner);
    PlayerNav Nav => UiNav.For(_owner);
    GameInput.PlayerControls Controls => GameInput.For(_owner);

    const string HiddenClass = "skills-panel-root--hidden";
    const string ChooseClass = "sp-card--choose";
    const string TownHint = "Click a skill, then a slot · Press K to close";
    const string ChooseHint = "Click a slot or press its key · Esc to cancel";
    const string LookOnlyHint = "Change skills in town or at difficulty 1 · Press K to close";
    const string GamepadTownHint = "A Choose skill · LT/RT Spokes · LB/RB Panels · B Close";
    const string GamepadChooseHint = "A Equip in slot · B Cancel";
    const string GamepadLookOnlyHint = "Change skills in town or at difficulty 1 · LT/RT Spokes · LB/RB Panels · B Close";
    static readonly string[] StanceClasses = { "sp-card--stance-str", "sp-card--stance-agi", "sp-card--stance-int" };

    // Filters: Show picks one, Element any of the chosen element tags, Type all of the chosen tags
    const string ChipClass = "sp-chip";
    const string ChipSelectedClass = "sp-chip--selected";
    enum ShowFilter { All, Available, Equipped }
    static readonly SkillTags[] FilterElements = { SkillTags.Physical, SkillTags.Fire, SkillTags.Cold, SkillTags.Lightning, SkillTags.Poison };
    const SkillTags ElementTags = SkillTags.Elemental | SkillTags.Physical | SkillTags.Fire | SkillTags.Cold | SkillTags.Lightning | SkillTags.Poison;
    static readonly SkillTags[] FilterTypes =
        ((SkillTags[])Enum.GetValues(typeof(SkillTags))).Where(tag => tag != SkillTags.None && (tag & ElementTags) == 0).ToArray();

    /// <summary>One active skill slot in the panel.</summary>
    class SlotView
    {
        public VisualElement Element;
        public VisualElement Icon;
        public Label Name;
        public Label Key;                               // The key that uses it
        public Func<ActiveSkill> GetEquipped;
        public ActiveSkill Shown;
        public bool ShownOnce;
    }

    PanelRenderer _panelRenderer;
    bool _bound;
    int _boundVersion = -1;
    bool _open;

    VisualElement _root, _panel;
    ActiveSkillPicker _wheel;      // Made in Bind: UI elements can't be made while the component is constructed
    Label _hint;
    readonly List<SlotView> _activeSlots = new List<SlotView>();
    ActiveSkill _pending;       // The skill clicked on the wheel, waiting for a slot
    bool _wheelDirty = true;
    float3 _shownAttributes;
    Equipment.GearKinds? _shownGear;

    int _keyVersion = -1;           // GameInput.Version the key labels are from

    ShowFilter _show = ShowFilter.Available;
    SkillTags _elements;
    SkillTags _types;
    readonly Dictionary<ShowFilter, Label> _showChips = new Dictionary<ShowFilter, Label>();
    readonly Dictionary<SkillTags, Label> _elementChips = new Dictionary<SkillTags, Label>();
    readonly Dictionary<SkillTags, Label> _typeChips = new Dictionary<SkillTags, Label>();
    TextField _search;
    Label _count;

    void Awake()
    {
        if (GameInput.Actions.asset.FindAction("Player/Skills") == null)
            Debug.LogWarning("SkillsPanelHUD: no Player/Skills input action. Reimport InputSystem_Actions.inputactions.", this);
    }

    void OnEnable()
    {
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
        // In every player's tabs; another of the owner's panels opening closes it
        for (int i = 0; i < GameInput.MaxPlayers; i++)
        {
            int player = i;
            _openChanged[i] = openPanel => OnMenuOpenChanged(player, openPanel);
            MenuPanels.For(i).OpenChanged += _openChanged[i];
            MenuPanels.For(i).AddTab(this, MenuTab.Skills, open => SetOpenBy(player, open));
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
        _root = root.Q<VisualElement>("skillsPanelRoot");
        _panel = root.Q<VisualElement>("panel");
        var activeContainer = root.Q<VisualElement>("activeSlots");
        var wheelHolder = root.Q<VisualElement>("wheelHolder");
        var cardHolder = root.Q<VisualElement>("cardHolder");
        var filters = root.Q<VisualElement>("filters");
        _hint = root.Q<Label>("hint");
        if (_root == null || _panel == null || activeContainer == null || _hint == null || wheelHolder == null || cardHolder == null || filters == null)
        {
            Debug.LogError("SkillsPanelHUD: SkillsPanel.uxml is missing elements. Is it the Panel Renderer's Source Asset?", this);
            return false;
        }

        UiNav.Register(_root);
        _pending = null;
        if (_wheel == null) _wheel = new ActiveSkillPicker();
        wheelHolder.Clear();
        wheelHolder.Add(_wheel.Wheel);
        wheelHolder.RegisterCallback<GeometryChangedEvent>(_ => FitWheel(wheelHolder));
        cardHolder.Clear();
        cardHolder.Add(_wheel.Card);
        _wheel.Picked = PickOnWheel;
        BuildFilters(filters);
        BuildActiveSlots(activeContainer);
        _wheelDirty = true;
        return true;
    }

    void Update()
    {
        // Any player's toggle
        for (int i = 0; i < GameInput.PlayerCount; i++)
            if (MenuPanels.For(i).TogglePressed(GameInput.For(i).Actions.asset.FindAction("Player/Skills")))
                SetOpenBy(i, !_open);

        if (!_bound || !_open) return;

        // Esc or B: lets go of the chosen skill first, then closes the panel
        if (Menus.BackPressed && !Menus.IsTyping)
        {
            if (_pending != null) SetPending(null);
            else SetOpen(false);
            return;
        }
        // Skills can't be changed everywhere; elsewhere the panel is look-only
        bool canChange = GameArea.CanChangeLoadout;
        bool gamepad = Nav.UsingGamepad;
        if (!canChange && _pending != null) SetPending(null);
        _hint.text = !canChange ? (gamepad ? GamepadLookOnlyHint : LookOnlyHint)
                   : _pending != null ? (gamepad ? GamepadChooseHint : ChooseHint)
                   : gamepad ? GamepadTownHint : TownHint;

        // LT/RT: the wheel's next spoke
        if (Menus.PagePressed != 0 && _pending == null)
        {
            var node = _wheel.TurnSpoke(Menus.PagePressed);
            if (node != null) Nav.Focus(node);
        }
        // A skill waiting for a slot: that slot's key puts it there (keyboard; a controller's A is the slot it's on). Not a
        // mouse button: those click the slot cards (a left click on a card would otherwise be the left-click slot's key)
        if (_pending != null && !gamepad && Controls != null)
            for (int i = 0; i < _activeSlots.Count; i++)
                if (Controls.Skills[i].WasPressedThisFrame() && Controls.Skills[i].activeControl?.device is not Mouse)
                {
                    EquipPending(i);
                    break;
                }

        // After a rebind or a switch between keyboard and gamepad
        if (_keyVersion != GameInput.Version)
        {
            _keyVersion = GameInput.Version;
            for (int i = 0; i < _activeSlots.Count; i++) _activeSlots[i].Key.text = KeyLabel(i);
            _wheelDirty = true;
        }
        foreach (var view in _activeSlots) RefreshSlot(view);
        // Stances: its card's border in the current stance's attribute colour
        for (int i = 0; i < _activeSlots.Count; i++)
        {
            var slot = ActiveSlot(i);
            int stance = slot != null && !slot.IsEmpty && slot.EquippedSkill.Type == SkillType.Stances ? slot.Variant : -1;
            for (int s = 0; s < StanceClasses.Length; s++) _activeSlots[i].Element.EnableInClassList(StanceClasses[s], stance == s);
        }

        // The wheel again when a slot changed or the attributes did
        if (math.any(CurrentAttributes() != _shownAttributes) || SkillTooltip.CurrentGear(_owner) != _shownGear) _wheelDirty = true;
        if (_wheelDirty) BuildWheel();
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
            // Their slots and skills now
            foreach (var view in _activeSlots) view.ShownOnce = false;
            _keyVersion = -1;
        }
        SetOpen(open);
    }

    void SetOpen(bool open)
    {
        // Closing: the skills marked "New" were seen
        if (_open && !open && ActiveSkillManager.For(_owner) != null) ActiveSkillManager.For(_owner).MarkNewSkillsSeen();
        _open = open;
        Menus.SetOpen(this, open);
        if (!_bound) return;
        _root.EnableInClassList(HiddenClass, !open);
        SetPending(null);
        if (open) Nav.Register(_root);
        Nav.SetScope(this, _panel, open);
        if (!open) return;
        ResetFilters();
        _wheelDirty = true;
        BuildWheel();
        // A controller starts on the first slot's skill (when the filters show it), else the first skill they show
        var first = ActiveSlot(0)?.EquippedSkill;
        if (first != null && Matches(first)) _wheel.Highlight(first);
        var node = _wheel.NodeOf(_wheel.Highlighted);
        if (node != null) Nav.Focus(node);
    }

    // ---------- Slots ----------

    void BuildActiveSlots(VisualElement container)
    {
        container.Clear();
        _activeSlots.Clear();
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            var view = new SlotView { GetEquipped = () => ActiveSlot(index)?.EquippedSkill };

            view.Element = new VisualElement();
            view.Element.AddToClassList("sp-card");
            view.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
            view.Icon.AddToClassList("sp-card__icon");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("sp-card__text");
            view.Name = new Label { pickingMode = PickingMode.Ignore };
            view.Name.AddToClassList("sp-card__name");
            view.Key = new Label(KeyLabel(index)) { pickingMode = PickingMode.Ignore };
            view.Key.AddToClassList("sp-card__key");
            text.Add(view.Name);
            text.Add(view.Key);
            view.Element.Add(view.Icon);
            view.Element.Add(text);

            // With a skill waiting: equip it here. Otherwise: show this slot's skill on the wheel.
            Action click = () =>
            {
                if (_pending != null) EquipPending(index);
                else ShowSlotSkill(index);
            };
            view.Element.RegisterCallback<ClickEvent>(_ => click());
            UiNav.Clickable(view.Element, click);
            UiNav.Hover(view.Element, () =>
            {
                var skill = ActiveSlot(index)?.EquippedSkill;
                if (skill != null && _pending == null) _wheel.Highlight(skill);
            }, () => { });
            container.Add(view.Element);
            _activeSlots.Add(view);
        }
    }

    ActiveSkillSlot ActiveSlot(int index)
    {
        var manager = ActiveSkillManager.For(_owner);
        if (manager == null) return null;
        return index switch { 0 => manager.Slot1, 1 => manager.Slot2, 2 => manager.Slot3, _ => manager.Slot4 };
    }

    string KeyLabel(int index)
    {
        var label = Controls != null ? Controls.Label(Controls.Skills[index]) : "";
        return string.IsNullOrEmpty(label) ? "Unbound" : label;
    }

    void RefreshSlot(SlotView view)
    {
        var skill = view.GetEquipped();
        if (view.ShownOnce && skill == view.Shown) return;
        view.Shown = skill;
        view.ShownOnce = true;

        Describe(skill, out var name, out var icon, out _);
        view.Name.text = skill == null ? "Empty" : name;
        view.Icon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);

        // A slot changed: the wheel's keys
        _wheelDirty = true;
    }

    // ---------- Filters ----------

    void BuildFilters(VisualElement container)
    {
        container.Clear();
        _showChips.Clear();
        _elementChips.Clear();
        _typeChips.Clear();

        var row = AddFilterRow(container, "Show");
        foreach (ShowFilter show in Enum.GetValues(typeof(ShowFilter)))
            _showChips[show] = AddChip(row, show.ToString(), () => { _show = show; FiltersChanged(); });
        AddSpacer(row);
        var searchTitle = new Label("Search");
        searchTitle.AddToClassList("sp-filter-title");
        row.Add(searchTitle);
        _search = new TextField();
        _search.AddToClassList("sp-search");
        _search.RegisterValueChangedCallback(_ => FiltersChanged());
        MenuPanels.TrackTyping(_search);
        row.Add(_search);
        AddSpacer(row);
        _count = new Label { pickingMode = PickingMode.Ignore };
        _count.AddToClassList("sp-filter-count");
        row.Add(_count);

        row = AddFilterRow(container, "Element");
        foreach (var element in FilterElements)
            _elementChips[element] = AddChip(row, element.ToString(), () =>
            {
                _elements ^= element;
                FiltersChanged();
            });

        row = AddFilterRow(container, "Type");
        foreach (var tag in FilterTypes)
            _typeChips[tag] = AddChip(row, ItemText.SplitWords(tag.ToString()), () =>
            {
                _types ^= tag;
                FiltersChanged();
            });

        ResetFilters();
    }

    static VisualElement AddFilterRow(VisualElement container, string title)
    {
        var row = new VisualElement();
        row.AddToClassList("sp-filter-row");
        var label = new Label(title) { pickingMode = PickingMode.Ignore };
        label.AddToClassList("sp-filter-title");
        row.Add(label);
        container.Add(row);
        return row;
    }

    static void AddSpacer(VisualElement row)
    {
        var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
        spacer.AddToClassList("sp-filter-spacer");
        row.Add(spacer);
    }

    static Label AddChip(VisualElement row, string text, Action onClick)
    {
        var chip = new Label(text);
        chip.AddToClassList(ChipClass);
        chip.RegisterCallback<ClickEvent>(_ => onClick());
        UiNav.Clickable(chip, onClick);
        row.Add(chip);
        return chip;
    }

    // Each time the panel opens: only the skills the character can use now
    void ResetFilters()
    {
        _show = ShowFilter.Available;
        _elements = SkillTags.None;
        _types = SkillTags.None;
        _search?.SetValueWithoutNotify("");
        FiltersChanged();
    }

    void FiltersChanged()
    {
        foreach (var pair in _showChips) pair.Value.EnableInClassList(ChipSelectedClass, pair.Key == _show);
        foreach (var pair in _elementChips) pair.Value.EnableInClassList(ChipSelectedClass, (_elements & pair.Key) != 0);
        foreach (var pair in _typeChips) pair.Value.EnableInClassList(ChipSelectedClass, (_types & pair.Key) != 0);
        _wheel?.SetFilter(Matches);
        UpdateCount();
    }

    bool Matches(ActiveSkill skill)
    {
        if (_show == ShowFilter.Available && !_wheel.Usable(skill)) return false;
        if (_show == ShowFilter.Equipped && KeyOfSlot(skill) == null) return false;
        if (_elements != SkillTags.None && (skill.Tags & _elements) == 0) return false;
        if ((skill.Tags & _types) != _types) return false;
        var search = _search != null ? _search.value?.Trim() : null;
        if (string.IsNullOrEmpty(search)) return true;
        Describe(skill, out var name, out _, out _);
        return name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // "12 of 41 skills"
    void UpdateCount()
    {
        if (_count == null || _wheel == null) return;
        var skills = ActiveSkillManager.For(_owner)?.AllSkills;
        int total = 0, shown = 0;
        if (skills != null)
            foreach (var skill in skills)
            {
                if (skill == null) continue;
                total++;
                if (Matches(skill)) shown++;
            }
        _count.text = $"{shown} of {total} skills";
    }

    // ---------- Skill wheel ----------

    // The wheel as big as its space allows (it's laid out at SkillWheel.Size and scaled around its centre)
    void FitWheel(VisualElement holder)
    {
        var size = holder.contentRect.size;
        if (size.x <= 0f || size.y <= 0f) return;
        float scale = Mathf.Clamp(Mathf.Min(size.x, size.y) / SkillWheel.Size, 0.5f, 1.6f);
        _wheel.Wheel.style.scale = new Scale(new Vector3(scale, scale, 1f));
    }

    // Every skill; equipped ones show their slot's key
    void BuildWheel()
    {
        _wheelDirty = false;
        var manager = ActiveSkillManager.For(_owner);
        var characters = CharacterManager.For(_owner);
        _shownAttributes = CurrentAttributes();
        _shownGear = SkillTooltip.CurrentGear(_owner);
        _wheel.Show(manager != null ? manager.AllSkills : null, Badge, _shownAttributes,
                    characters != null ? characters.Class : null, SkillTooltip.CurrentStats(_owner), _shownGear);
        _wheel.Wheel.SetPending(_pending);
        UpdateCount();     // Available and Equipped change with the attributes and slots
    }

    float3 CurrentAttributes()
    {
        var stats = SkillTooltip.CurrentStats(_owner);
        return stats is StatBlock s ? SkillRequirements.Attributes(s) : ClassAttributes(CharacterManager.For(_owner));
    }

    // Without a player entity (yet): what the class has at the character's level
    static float3 ClassAttributes(CharacterManager characters)
    {
        if (characters == null || characters.Class == null) return float3.zero;
        var characterClass = characters.Class;
        return new float3(characterClass.StrengthPerLevel, characterClass.AgilityPerLevel, characterClass.IntelligencePerLevel) * characters.StartingLevel;
    }

    // On the wheel: the key of the slot it's in, or "New" for a skill the character's level reached since it last looked
    string Badge(ActiveSkill skill)
    {
        var key = KeyOfSlot(skill);
        if (key != null) return key;
        var manager = ActiveSkillManager.For(_owner);
        return manager != null && manager.IsNew(skill) ? SkillWheel.NewBadge : null;
    }

    string KeyOfSlot(ActiveSkill skill)
    {
        for (int i = 0; i < _activeSlots.Count; i++)
            if (ActiveSlot(i)?.EquippedSkill == skill) return KeyLabel(i);
        return null;
    }

    // A skill clicked on the wheel: where skills can be changed it waits for a slot; elsewhere it's only shown
    void PickOnWheel(ActiveSkill skill)
    {
        _wheel.Highlight(skill);
        if (!GameArea.CanChangeLoadout) return;
        SetPending(_pending == skill ? null : skill);
        // A controller goes to the slots to pick one
        if (_pending != null && Nav.UsingGamepad && _activeSlots.Count > 0) Nav.Focus(_activeSlots[0].Element);
    }

    void SetPending(ActiveSkill skill)
    {
        _pending = skill;
        _wheel?.Wheel.SetPending(skill);
        foreach (var view in _activeSlots) view.Element.EnableInClassList(ChooseClass, skill != null);
        if (_wheel == null) return;
        _wheel.SetStatus(skill != null ? "Choose a slot for it" : "");
        if (skill != null) _wheel.Highlight(skill);
    }

    // Equips the waiting skill in a slot; a skill from another slot swaps places with that slot's
    void EquipPending(int index)
    {
        var skill = _pending;
        SetPending(null);
        if (skill == null || !GameArea.CanChangeLoadout) return;
        var slot = ActiveSlot(index);
        var current = slot != null ? slot.EquippedSkill : null;
        if (slot != null && skill != current)
        {
            ActiveSkillSlot other = null;
            for (int i = 0; i < _activeSlots.Count; i++)
                if (i != index && ActiveSlot(i)?.EquippedSkill == skill) other = ActiveSlot(i);
            if (other != null) other.UnequipSkill();
            slot.EquipSkill(skill);
            if (other != null && current != null) other.EquipSkill(current);
        }
        BuildWheel();
        var node = _wheel.NodeOf(skill);
        if (node != null) Nav.Focus(node);
    }

    // A slot clicked with nothing waiting: its skill on the card, and focus on its node
    void ShowSlotSkill(int index)
    {
        var skill = ActiveSlot(index)?.EquippedSkill;
        if (skill == null) return;
        _wheel.Highlight(skill);
        var node = _wheel.NodeOf(skill);
        if (node != null && Nav.UsingGamepad) Nav.Focus(node);
    }

    static void Describe(ActiveSkill skill, out string name, out Sprite icon, out string description)
    {
        name = skill == null ? "" : string.IsNullOrEmpty(skill.Name) ? skill.name : skill.Name;
        icon = skill != null ? skill.Icon : null;
        description = skill != null ? skill.Description : "";
    }
}
