using System;
using System.Collections.Generic;
using System.Linq;
using Equipment;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Character panel toggled with the Inventory action (I): the player's equipped items and their stats.
/// Clicking a slot opens a picker left of the panel with the found items that fit it (and Unequip); hovering one
/// previews the stats with it equipped (SwapPreview) and shows it beside the equipped item, clicking equips it. The
/// panel itself never changes size, so it stays put while the picker opens and closes.
/// Equipment comes from InventoryManager, stats from the player entity while the panel is open.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public class CharacterPanelHUD : MonoBehaviour, IPerPlayer
{
    /// <summary>Whose HUD this is: 0 is player 1 (the rig's own); player 2's copy is made by CoopManager.</summary>
    public int PlayerIndex { get; set; }

    PlayerMenus Menus => MenuPanels.For(PlayerIndex);
    PlayerNav Nav => UiNav.For(PlayerIndex);
    GameInput.PlayerControls Controls => GameInput.For(PlayerIndex);

    const string HiddenClass = "character-panel-root--hidden";
    const string TooltipVisibleClass = "cp-tooltip--visible";
    const string PickerHiddenClass = "cp-picker--hidden";
    const string NoteHiddenClass = "cp-preview__note--hidden";
    const string CompareHiddenClass = "cp-compare--hidden";
    const string CardHiddenClass = "cp-card--hidden";
    const string SlotPickingClass = "cp-slot--picking";
    const string ChipSelectedClass = "cp-chip--selected";
    const string RowChangedClass = "cp-row--changed";
    const string DeltaBetterClass = "cp-row__delta--better";
    const string DeltaWorseClass = "cp-row__delta--worse";
    const string NoValue = "–";
    const string PreviewIdleText = "Hover an item to see how your stats change";
    const string ClosedText = "Click a slot to see the items you can swap to";
    const string LookOnlyText = "Equipment can only be changed in town or at difficulty 1";
    const string TownHint = "Click a slot to swap · Press I to close";
    const string LookOnlyHint = "Change equipment in town or at difficulty 1 · Press I to close";
    const string GamepadTownHint = "A Swap · LB/RB Panels · B Close";
    const string GamepadLookOnlyHint = "Change equipment in town or at difficulty 1 · LB/RB Panels · B Close";
    const float Gap = 8f;
    const float ScreenMargin = 16f;
    const int OptionsPerPage = 14;
    // The equipment doll: a grid of SlotSize cells SlotGap apart, see BuildSlots
    const float SlotSize = 64f;
    const float SlotGap = 8f;

    static readonly Color EmptySlotBorder = new Color32(58, 63, 75, 255);

    class SlotView
    {
        public string Name;
        public Func<InventoryManager, InventorySlot> GetSlot;
        public VisualElement Element;
        public VisualElement Icon;
        public Label Label;
        public Item ShownItem;
    }

    class StatRow
    {
        public VisualElement Element;
        public Label Name, Value, Delta;
        public string FixedName;
        public Func<Snapshot, string> GetName;      // Names that depend on the player (resource type)
        public Func<Snapshot, float> Number;        // Compared by the swap preview; higher is always better
        public Func<float, string> Format;          // Number as text, without a sign
        public Func<Snapshot, string> Text;
        public string ShownName, ShownValue, ShownDelta;
    }

    // Everything the stat rows read, taken from the player entity once per frame
    struct Snapshot
    {
        public bool HasPlayer;
        public StatBlock Stats;
        public Health Health;
        public Resource Resource;
        public Armor Armor;
        public int Level;
        public ClassType Class;
        public ResourceType ResourceType;
        public bool HasCombatConfig;
        public CombatConfig Combat;
    }

    // One of the item cards shown side by side while a picker option is hovered
    class CompareCard
    {
        public VisualElement Element;
        public Label Title, Subtitle;
        public VisualElement Body, Marks;

        public static CompareCard Find(VisualElement element) => element == null ? null : new CompareCard
        {
            Element = element,
            Title = element.Q<Label>(className: "cp-card__title"),
            Subtitle = element.Q<Label>(className: "cp-card__subtitle"),
            Body = element.Q<VisualElement>(className: "cp-card__body"),
            Marks = element.Q<VisualElement>(className: "cp-card__marks"),
        };

        // Hidden without an item; compareTo marks the differences like the item drop window
        public void Show(Item item, Item compareTo)
        {
            Element.EnableInClassList(CardHiddenClass, item == null);
            if (item == null) return;
            Title.text = item.BaseItem.Name;
            Title.style.color = ItemText.TitleColor(item);
            Subtitle.text = ItemText.Subtitle(item);
            ItemStatRows.Fill(Body, item, compareTo);
            Marks?.Clear();
            if (Marks != null) ItemMarks.AddShown(Marks, item);
            var border = ItemText.TitleColor(item);
            Element.style.borderTopColor = border;
            Element.style.borderBottomColor = border;
            Element.style.borderLeftColor = border;
            Element.style.borderRightColor = border;
        }
    }

    const string SlotNewClass = "cp-slot--new";     // A found item the player hasn't looked at fits it (NewItems)

    enum OptionState { Available, Equipped, Elsewhere, Unequip }

    PanelRenderer _panelRenderer;
    bool _bound;
    int _boundVersion = -1;
    bool _open;

    VisualElement _root;
    VisualElement _panel;
    Label _header;
    Label _gold;    // The account's gold, shared by its characters
    Label _hint;
    VisualElement _tooltip;
    Label _tooltipTitle, _tooltipSubtitle;
    VisualElement _tooltipBody;
    readonly List<SlotView> _slots = new List<SlotView>();
    readonly List<StatRow> _rows = new List<StatRow>();
    bool _slotsDirty = true;
    int _newItemsVersion;

    // Swap picker
    VisualElement _picker, _pickerFilters;
    Label _pickerTitle;
    VisualElement _pickerList, _statsTop, _statsLeft, _statsRight;
    Pager _pickerPager;
    Label _previewTitle, _previewNote;
    VisualElement _compare;
    CompareCard _equippedCard, _hoveredCard;
    SlotView _pickerSlot;               // The slot the picker is open for; null while it's closed
    Rarity? _rarityFilter;
    bool _favoriteFilter;
    ItemTag _tagFilter;
    float _pickerTop;
    bool _pickerDirty;

    // The hovered picker option: equipment stats as they are and with it equipped
    bool _previewing;
    StatBlock _previewCurrent, _previewChanged;

    InventoryManager _subscribedInventory;
    Snapshot _snapshot;

    InputAction _toggleAction;

    bool CanPreview => _snapshot.HasPlayer && _snapshot.HasCombatConfig;

    void Awake()
    {
        _toggleAction = Controls.Actions.asset.FindAction("Player/Inventory");
        if (_toggleAction == null)
            Debug.LogWarning("CharacterPanelHUD: no Player/Inventory input action. Reimport InputSystem_Actions.inputactions.", this);
    }

    void OnEnable()
    {
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
        Menus.OpenChanged += OnMenuOpenChanged;
        Menus.AddTab(this, MenuTab.Character, SetOpen);
    }

    void OnDisable()
    {
        Menus.RemoveTab(this);
        Menus.OpenChanged -= OnMenuOpenChanged;
        if (_open) SetOpen(false);
        _panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        Unsubscribe();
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
        // The player's half of the screen in co-op
        PlayerHud.Register(root, PlayerIndex);

        _bound = Bind(root);
        _boundVersion = version;
        if (_bound) SetOpen(_open);
    }

    bool Bind(VisualElement root)
    {
        _root = root.Q<VisualElement>("characterPanelRoot");
        _panel = root.Q<VisualElement>("panel");
        _header = root.Q<Label>("header");
        _gold = root.Q<Label>("gold");
        _hint = root.Q<Label>("hint");
        var slotGrid = root.Q<VisualElement>("slotGrid");
        _statsTop = root.Q<VisualElement>("statsTop");
        _statsLeft = root.Q<VisualElement>("statsLeft");
        _statsRight = root.Q<VisualElement>("statsRight");
        _tooltip = root.Q<VisualElement>("tooltip");
        _tooltipTitle = root.Q<Label>("tooltipTitle");
        _tooltipSubtitle = root.Q<Label>("tooltipSubtitle");
        _tooltipBody = root.Q<VisualElement>("tooltipBody");
        _picker = root.Q<VisualElement>("picker");
        _pickerTitle = root.Q<Label>("pickerTitle");
        _pickerFilters = root.Q<VisualElement>("pickerFilters");
        _pickerList = root.Q<VisualElement>("pickerList");
        _previewTitle = root.Q<Label>("previewTitle");
        _previewNote = root.Q<Label>("previewNote");
        _compare = root.Q<VisualElement>("compare");
        _equippedCard = CompareCard.Find(root.Q<VisualElement>("compareEquipped"));
        _hoveredCard = CompareCard.Find(root.Q<VisualElement>("compareHovered"));
        if (_root == null || _panel == null || _header == null || _gold == null || _hint == null || slotGrid == null || _statsTop == null || _statsLeft == null || _statsRight == null || _tooltip == null ||
            _picker == null || _pickerTitle == null || _pickerFilters == null || _pickerList == null ||
            _previewTitle == null || _previewNote == null || _compare == null || _equippedCard?.Body == null || _hoveredCard?.Body == null)
        {
            Debug.LogError("CharacterPanelHUD: CharacterPanel.uxml is missing elements. Is it the Panel Renderer's Source Asset?", this);
            return false;
        }

        // Moved up when they'd reach past the bottom of the screen, once their height is known
        _picker.RegisterCallback<GeometryChangedEvent>(_ => ClampTop(_picker, _pickerTop));
        _compare.RegisterCallback<GeometryChangedEvent>(_ =>
        {
            ClampTop(_compare, _pickerTop);
            PlaceCompareSide();
        });
        TooltipBounds.KeepOnScreen(_tooltip, ScreenMargin);

        Nav.Register(_root);
        _pickerPager = Pager.After(_pickerList);
        BuildSlots(slotGrid);
        BuildStats();
        _pickerSlot = null;
        ClosePicker();
        _slotsDirty = true;
        return true;
    }

    void Update()
    {
        if (Menus.TogglePressed(_toggleAction))
            SetOpen(!_open);

        if (!_bound || !_open) return;

        // Esc or B closes the picker first, then the panel
        if (Menus.BackPressed && !Menus.IsTyping)
        {
            if (_pickerSlot != null) ClosePicker();
            else SetOpen(false);
            return;
        }
        // LT/RT: the picker's pages while it's open (the stats all fit, so they have none)
        if (Menus.PagePressed != 0 && _pickerSlot != null) _pickerPager.Turn(Menus.PagePressed);
        // A click anywhere but the picker or a slot closes the picker (slots open their own or close it themselves)
        if (_pickerSlot != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !PointerOnPickerOrSlot())
            ClosePicker();
        // Equipment can't be changed everywhere; elsewhere the panel is look-only
        bool canChange = GameArea.CanChangeLoadout;
        bool gamepad = Nav.UsingGamepad;
        _hint.text = canChange ? (gamepad ? GamepadTownHint : TownHint) : (gamepad ? GamepadLookOnlyHint : LookOnlyHint);
        if (!canChange && _pickerSlot != null) ClosePicker();
        // The preview line says what to do while there's nothing to preview
        if (_pickerSlot == null)
        {
            string idle = canChange ? ClosedText : LookOnlyText;
            if (_previewTitle.text != idle) _previewTitle.text = idle;
        }

        var account = AccountManager.Instance;
        string gold = account != null ? $"{account.Gold:N0} gold" : "";
        if (_gold.text != gold) _gold.text = gold;

        Subscribe();
        if (_slotsDirty || _newItemsVersion != NewItems.Version) RefreshSlots();
        RefreshStats();
        if (_pickerSlot != null && _pickerDirty) BuildPicker();
    }

    // Another menu panel opened: close this one
    void OnMenuOpenChanged(object openPanel)
    {
        if (_open && openPanel != null && !ReferenceEquals(openPanel, this)) SetOpen(false);
    }

    void SetOpen(bool open)
    {
        _open = open;
        Menus.SetOpen(this, open);
        if (!_bound) return;
        _root.EnableInClassList(HiddenClass, !open);
        if (!open)
        {
            ClosePicker();
            HideTooltip();
        }
        Nav.SetScope(this, _panel, open);
        _slotsDirty = true;
    }

    // InventoryManager may not exist yet when this is enabled, so subscribe once it does
    void Subscribe()
    {
        var inventory = InventoryManager.For(PlayerIndex);
        if (inventory == _subscribedInventory) return;
        Unsubscribe();
        if (inventory == null) return;
        inventory.StatsChanged += OnInventoryChanged;
        _subscribedInventory = inventory;
        _slotsDirty = true;
        _pickerDirty = true;
    }

    void Unsubscribe()
    {
        if (_subscribedInventory != null) _subscribedInventory.StatsChanged -= OnInventoryChanged;
        _subscribedInventory = null;
    }

    void OnInventoryChanged(StatSummary summary)
    {
        _slotsDirty = true;
        _pickerDirty = true;
    }

    // ---------- Equipment ----------

    // Where each item is worn, on a 3 x 6 grid (column, row, rows tall). The top-left cell is the name card (header).
    void BuildSlots(VisualElement grid)
    {
        // Keep the name card, which is part of the UXML
        foreach (var view in _slots) view.Element.RemoveFromHierarchy();
        _slots.Clear();
        AddSlot(grid, "Head", m => m.HeadSlot, 1, 0);
        AddSlot(grid, "Amulet", m => m.AmuletSlot, 2, 0);
        AddSlot(grid, "Hands", m => m.HandsSlot, 0, 1, 2);
        AddSlot(grid, "Chest", m => m.ChestSlot, 1, 1, 2);
        AddSlot(grid, "Shoulders", m => m.ShouldersSlot, 2, 1, 2);
        AddSlot(grid, "Ring", m => m.Ring1Slot, 0, 3);
        AddSlot(grid, "Belt", m => m.BeltSlot, 1, 3);
        AddSlot(grid, "Ring", m => m.Ring2Slot, 2, 3);
        AddSlot(grid, "Weapon", m => m.WeaponSlot, 0, 4, 2);
        AddSlot(grid, "Legs", m => m.LegsSlot, 1, 4);
        AddSlot(grid, "Boots", m => m.BootsSlot, 1, 5);
        AddSlot(grid, "Offhand", m => m.OffhandSlot, 2, 4, 2);
    }

    void AddSlot(VisualElement grid, string name, Func<InventoryManager, InventorySlot> getSlot, int column, int row, int rows = 1)
    {
        var view = new SlotView { Name = name, GetSlot = getSlot };
        view.Element = new VisualElement();
        view.Element.AddToClassList("cp-slot");
        view.Element.style.left = column * (SlotSize + SlotGap);
        view.Element.style.top = row * (SlotSize + SlotGap);
        view.Element.style.height = rows * SlotSize + (rows - 1) * SlotGap;
        view.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
        view.Icon.AddToClassList("cp-slot__icon");
        view.Label = new Label { pickingMode = PickingMode.Ignore };
        view.Label.AddToClassList("cp-slot__label");
        view.Element.Add(view.Icon);
        view.Element.Add(view.Label);
        var dot = new VisualElement { pickingMode = PickingMode.Ignore };
        dot.AddToClassList("cp-slot__dot");
        view.Element.Add(dot);

        UiNav.Hover(view.Element, () => ShowSlotTooltip(view), HideTooltip);
        Action click = () =>
        {
            if (_pickerSlot == view) ClosePicker();
            else if (GameArea.CanChangeLoadout) OpenPicker(view);
        };
        view.Element.RegisterCallback<ClickEvent>(_ => click());
        UiNav.Clickable(view.Element, click);

        grid.Add(view.Element);
        _slots.Add(view);
    }

    void RefreshSlots()
    {
        _slotsDirty = false;
        _newItemsVersion = NewItems.Version;
        var inventory = InventoryManager.For(PlayerIndex);
        foreach (var view in _slots)
        {
            var slot = inventory != null ? view.GetSlot(inventory) : null;
            var item = slot != null && !slot.IsEmpty ? slot.EquippedItem : null;
            view.ShownItem = item;
            view.Element.EnableInClassList(SlotNewClass, slot != null && NewItems.Any(PlayerIndex, slot.SlotType));

            var icon = item != null ? item.BaseItem.Icon : null;
            view.Icon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
            // Empty: slot name. Equipped without an icon: item name.
            view.Label.text = item == null ? view.Name : icon == null ? item.BaseItem.Name : "";

            var border = item != null ? RarityColors.Get(item.Rarity) ?? EmptySlotBorder : EmptySlotBorder;
            view.Element.style.borderTopColor = border;
            view.Element.style.borderBottomColor = border;
            view.Element.style.borderLeftColor = border;
            view.Element.style.borderRightColor = border;
        }
    }

    // ---------- Tooltip ----------

    void ShowSlotTooltip(SlotView view)
    {
        if (view.ShownItem == null) { HideTooltip(); return; }

        // Right of the slot, in the root's coordinates. TooltipBounds slides it back when it reaches past the screen.
        var item = view.ShownItem;
        var position = view.Element.ChangeCoordinatesTo(_root, new Vector2(view.Element.layout.width + Gap, 0f));
        _tooltipTitle.text = item.BaseItem.Name;
        _tooltipTitle.style.color = ItemText.TitleColor(item);
        _tooltipSubtitle.text = ItemText.Subtitle(item);
        ItemStatRows.Fill(_tooltipBody, item, null);
        _tooltip.style.left = position.x;
        _tooltip.style.top = position.y;
        _tooltip.AddToClassList(TooltipVisibleClass);
    }

    void HideTooltip() => _tooltip?.RemoveFromClassList(TooltipVisibleClass);

    void ClampTop(VisualElement element, float desiredTop)
    {
        float maxTop = _root.layout.height - ScreenMargin - element.layout.height;
        float top = Mathf.Max(ScreenMargin, Mathf.Min(desiredTop, maxTop));
        if (Mathf.Abs(top - element.resolvedStyle.top) > 0.5f) element.style.top = top;
    }

    // ---------- Swap picker ----------

    void OpenPicker(SlotView view)
    {
        HideTooltip();
        EndPreview();
        _pickerSlot = view;
        _rarityFilter = null;
        _favoriteFilter = false;
        _tagFilter = ItemTag.None;
        foreach (var other in _slots) other.Element.EnableInClassList(SlotPickingClass, other == view);
        _pickerPager.Reset();
        BuildPicker();
        var slot = InventoryManager.For(PlayerIndex) != null ? view.GetSlot(InventoryManager.For(PlayerIndex)) : null;
        if (slot != null) NewItems.Seen(PlayerIndex, slot.SlotType);
        // A controller moves through the picker until it closes, starting on its first item
        Nav.SetScope(_picker, _picker, true);
        Nav.FocusFirstOf(_pickerList.Children());

        // Left of the panel, level with its top
        var panelPosition = _panel.ChangeCoordinatesTo(_root, Vector2.zero);
        _picker.style.right = _root.layout.width - panelPosition.x + Gap;
        _picker.style.maxHeight = _root.layout.height - 2f * ScreenMargin;
        _pickerTop = panelPosition.y;
        _picker.style.top = _pickerTop;

        _picker.RemoveFromClassList(PickerHiddenClass);
        _previewNote.RemoveFromClassList(NoteHiddenClass);
    }

    void ClosePicker()
    {
        _pickerSlot = null;
        if (_picker != null) Nav.SetScope(_picker, _picker, false);
        EndPreview();
        HideTooltip();
        _picker?.AddToClassList(PickerHiddenClass);
        _previewNote?.AddToClassList(NoteHiddenClass);
        foreach (var slot in _slots) slot.Element.RemoveFromClassList(SlotPickingClass);
    }

    bool PointerOnPickerOrSlot()
    {
        var panel = _root.panel;
        if (panel == null) return false;
        var mouse = Mouse.current.position.ReadValue();
        // Screen positions count from the bottom, panel positions from the top
        var picked = panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, new Vector2(mouse.x, Screen.height - mouse.y)));
        for (var element = picked; element != null; element = element.parent)
            if (element == _picker || _slots.Exists(view => view.Element == element)) return true;
        return false;
    }

    // Filter chips, Unequip, then the slot's found items in database order (slot type, name, rarity)
    void BuildPicker()
    {
        _pickerDirty = false;
        EndPreview();
        HideTooltip();
        _pickerFilters.Clear();
        _pickerList.Clear();
        _pickerTitle.text = $"Swap {_pickerSlot.Name}";

        var inventory = InventoryManager.For(PlayerIndex);
        var slot = inventory != null ? _pickerSlot.GetSlot(inventory) : null;
        var database = AccountManager.Instance != null ? AccountManager.Instance.Items : null;
        if (slot == null || database == null)
        {
            AddPickerMessage("No inventory to equip from");
            return;
        }

        TakeSnapshot();
        // Every copy of the slot's kinds, in database order, favorites first within each kind and rarity
        var found = database.KeysFor(slot.SlotType)
                            .SelectMany(key => database.CopiesOf(key).OrderByDescending(item => item.Favorite))
                            .ToList();
        AddFilterChip("All", _rarityFilter == null, () => _rarityFilter = null);
        foreach (var rarity in found.Select(item => item.Rarity).Distinct().OrderBy(rarity => rarity))
        {
            var value = rarity;
            AddFilterChip(rarity.ToString(), _rarityFilter == rarity, () => _rarityFilter = value);
        }
        // Star and tags: toggles, all of the picked ones must match
        AddFilterChip(null, _favoriteFilter, () => _favoriteFilter = !_favoriteFilter).Add(ItemMarks.Star(true));
        foreach (var tag in ItemTags.All)
        {
            var value = tag;
            AddFilterChip(null, (_tagFilter & tag) != 0, () => _tagFilter ^= value).Add(ItemMarks.TagIcon(tag, true));
        }

        if (!slot.IsEmpty) _pickerList.Add(CreateOption(slot, null, OptionState.Unequip));
        int count = 0;
        foreach (var item in found)
        {
            if (_rarityFilter != null && item.Rarity != _rarityFilter) continue;
            if (_favoriteFilter && !item.Favorite) continue;
            if ((item.Tags & _tagFilter) != _tagFilter) continue;
            var holder = inventory.SlotWith(item.Guid);
            var state = holder == null ? OptionState.Available : holder == slot ? OptionState.Equipped : OptionState.Elsewhere;
            _pickerList.Add(CreateOption(slot, item, state));
            count++;
        }
        if (count == 0)
            AddPickerMessage(found.Count == 0 ? "No items found for this slot yet" : "No items found that match the filters");
        _pickerPager.Show(_pickerList.Children(), OptionsPerPage);
    }

    // A chip that sets a filter, then rebuilds the picker; text null for an icon chip (the caller adds the icon)
    Label AddFilterChip(string text, bool selected, Action apply)
    {
        var chip = new Label(text ?? "");
        chip.AddToClassList("cp-chip");
        if (text == null) chip.AddToClassList("cp-chip--icon");
        chip.EnableInClassList(ChipSelectedClass, selected);
        int index = _pickerFilters.childCount;
        Action pick = () =>
        {
            apply();
            _pickerPager.Reset();
            BuildPicker();
            // The chips are new: keep a controller on the same one
            if (index < _pickerFilters.childCount) Nav.Focus(_pickerFilters[index]);
        };
        chip.RegisterCallback<ClickEvent>(_ => pick());
        UiNav.Clickable(chip, pick);
        _pickerFilters.Add(chip);
        return chip;
    }

    void AddPickerMessage(string text)
    {
        var message = new Label(text);
        message.AddToClassList("cp-picker__empty");
        _pickerList.Add(message);
    }

    // One line: icon, name with rarity, and a note when it's equipped somewhere
    VisualElement CreateOption(InventorySlot slot, Item item, OptionState state)
    {
        var option = new VisualElement();
        option.AddToClassList("cp-option");
        if (state == OptionState.Equipped) option.AddToClassList("cp-option--current");
        if (state == OptionState.Elsewhere) option.AddToClassList("cp-option--disabled");

        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.AddToClassList("cp-option__icon");
        var sprite = item != null ? item.BaseItem.Icon : null;
        if (sprite != null) icon.style.backgroundImage = new StyleBackground(sprite);
        option.Add(icon);

        var name = new Label(item != null ? $"{item.BaseItem.Name}  <color={ItemText.RangeColor}>{item.Rarity}</color>" : "Unequip")
        {
            pickingMode = PickingMode.Ignore,
        };
        name.AddToClassList("cp-option__name");
        if (item != null) name.style.color = ItemText.TitleColor(item);
        option.Add(name);

        // The copy's star and tags
        var marks = new VisualElement { pickingMode = PickingMode.Ignore };
        marks.AddToClassList("cp-option__marks");
        ItemMarks.AddShown(marks, item);
        option.Add(marks);

        string note = state switch
        {
            OptionState.Equipped => "Equipped",
            OptionState.Elsewhere => "Other " + slot.SlotType,
            _ => null,
        };
        if (note != null)
        {
            var noteLabel = new Label(note) { pickingMode = PickingMode.Ignore };
            noteLabel.AddToClassList("cp-option__note");
            option.Add(noteLabel);
        }

        UiNav.Hover(option, () => HoverOption(slot, item, state), EndPreview);
        if (state != OptionState.Elsewhere)
        {
            option.RegisterCallback<ClickEvent>(_ => PickOption(slot, item, state));
            UiNav.Clickable(option, () => PickOption(slot, item, state));
        }
        return option;
    }

    void HoverOption(InventorySlot slot, Item item, OptionState state)
    {
        EndPreview();
        ShowCompare(slot.IsEmpty ? null : slot.EquippedItem, state == OptionState.Equipped ? null : item);
        if (state != OptionState.Available && state != OptionState.Unequip) return;

        var inventory = InventoryManager.For(PlayerIndex);
        if (inventory == null) return;
        var before = SwapPreview.ItemsWith(inventory, slot, slot.EquippedItem).ToList();
        var after = SwapPreview.ItemsWith(inventory, slot, item).ToList();
        _previewCurrent = SwapPreview.EquipmentStats(before);
        _previewChanged = SwapPreview.EquipmentStats(after);
        _previewing = true;

        var powers = PowerChanges(before, after);
        _previewTitle.text = (item != null ? $"With {item.Rarity} {item.BaseItem.Name}" : $"With no {_pickerSlot.Name}") +
                             (powers.Count > 0 ? "   " + string.Join("  ", powers) : "");
    }

    void EndPreview()
    {
        _previewing = false;
        if (_previewTitle != null) _previewTitle.text = PreviewIdleText;
        _compare?.AddToClassList(CompareHiddenClass);
    }

    // The equipped item beside the hovered one (marked against it), left of the picker and level with its top
    void ShowCompare(Item equipped, Item hovered)
    {
        _equippedCard.Show(equipped, null);
        _hoveredCard.Show(hovered, equipped);
        if (equipped == null && hovered == null) return;
        _compare.style.top = _pickerTop;
        _compare.RemoveFromClassList(CompareHiddenClass);
        PlaceCompareSide();
    }

    // Left of the picker when the cards fit there, else right of the panel, else as far right as the screen allows
    void PlaceCompareSide()
    {
        float width = _compare.layout.width;
        if (float.IsNaN(width) || width <= 0f) return;    // Placed again once its size is known
        float pickerLeft = _picker.ChangeCoordinatesTo(_root, Vector2.zero).x;
        float panelRight = _panel.ChangeCoordinatesTo(_root, new Vector2(_panel.layout.width, 0f)).x;
        float screenRight = _root.layout.width - ScreenMargin;
        float left = pickerLeft - Gap - width >= ScreenMargin ? pickerLeft - Gap - width
                   : panelRight + Gap + width <= screenRight ? panelRight + Gap
                   : Mathf.Max(ScreenMargin, screenRight - width);
        _compare.style.right = StyleKeyword.Null;
        if (Mathf.Abs(left - _compare.resolvedStyle.left) > 0.5f) _compare.style.left = left;
    }

    void PickOption(InventorySlot slot, Item item, OptionState state)
    {
        var inventory = InventoryManager.For(PlayerIndex);
        if (inventory != null)
        {
            if (state == OptionState.Unequip) inventory.Unequip(slot);
            else if (state == OptionState.Available) inventory.Equip(slot, item);     // Warns when it can't
        }
        ClosePicker();
    }

    static List<string> PowerChanges(List<Item> before, List<Item> after)
    {
        var had = SwapPreview.Powers(before);
        var has = SwapPreview.Powers(after);
        var changes = new List<string>();
        foreach (var power in has.Where(power => !had.Contains(power))) changes.Add(Colored(true, "+" + power.DisplayName));
        foreach (var power in had.Where(power => !has.Contains(power))) changes.Add(Colored(false, "-" + power.DisplayName));
        return changes;
    }

    // The snapshot with the equipment part of the stats changed; same math as FinalizeStatsSystem for the rest
    static Snapshot Preview(in Snapshot snapshot, in StatBlock current, in StatBlock changed)
    {
        var preview = snapshot;
        preview.Stats = SwapPreview.Swap(snapshot.Stats, current, changed, snapshot.Combat.UnarmedWeaponReach);
        preview.Armor.Value = preview.Stats.Armor;
        preview.Health.MaxValue = preview.Stats.Health * (1f + snapshot.Health.MaxHealthMultiplier);
        preview.Resource.MaxValue = preview.Stats.Resource;
        preview.Resource.Regeneration = preview.Stats.ResourceRegeneration * (1f + snapshot.Resource.RegenerationMultiplier);
        return preview;
    }

    static string Delta(StatRow row, float before, float after) =>
        (after > before ? "+" : "-") + row.Format(Mathf.Abs(after - before));

    static string Colored(bool better, string text) =>
        $"<color={(better ? ItemText.BetterColor : ItemText.WorseColor)}>{text}</color>";

    // ---------- Stats ----------

    // Every stat at once, in boxes: vitals and attributes across the top, offense left of the equipment, defense right of it
    void BuildStats()
    {
        _statsTop.Clear();
        _statsLeft.Clear();
        _statsRight.Clear();
        _rows.Clear();

        var section = AddSection(_statsTop, "Vitals", "cp-box--vitals");
        AddRow(section, Affix.Health, "Health", s => s.Health.MaxValue, Whole, s => $"{s.Health.CurrentValue:0} / {s.Health.MaxValue:0}");
        AddRow(section, Affix.HealthRegeneration, "Health Regen", s => s.Stats.HealthRegeneration, Flat, s => $"{Flat(s.Stats.HealthRegeneration)}/s");
        AddRow(section, Affix.Resource, "", s => s.Resource.MaxValue, Whole, s => $"{s.Resource.CurrentValue:0} / {s.Resource.MaxValue:0}",
               getName: s => ResourceName(s.ResourceType));
        AddRow(section, Affix.ResourceRegeneration, "", s => s.Resource.Regeneration, Flat, s => $"{Flat(s.Resource.Regeneration)}/s",
               getName: s => $"{ResourceName(s.ResourceType)} Regen");
        AddRow(section, Affix.OutOfCombatHealthRegeneration, "Out of Combat Health Regen", s => s.Stats.OutOfCombatHealthRegeneration, Flat,
               s => $"{Flat(s.Stats.OutOfCombatHealthRegeneration)}/s");
        AddRow(section, Affix.OutOfCombatResourceRegeneration, "", s => s.Stats.OutOfCombatResourceRegeneration, Flat,
               s => $"{Flat(s.Stats.OutOfCombatResourceRegeneration)}/s", getName: s => $"Out of Combat {ResourceName(s.ResourceType)} Regen");

        section = AddSection(_statsTop, "Attributes", "cp-box--attributes");
        AddRow(section, Affix.Strength, "Strength", s => s.Stats.Strength, Flat);
        AddRow(section, Affix.Agility, "Agility", s => s.Stats.Agility, Flat);
        AddRow(section, Affix.Intelligence, "Intelligence", s => s.Stats.Intelligence, Flat);

        section = AddSection(_statsLeft, "Damage");
        AddRow(section, Affix.WeaponDamage, "Weapon Damage", s => s.Stats.WeaponDamage, Flat, s => s.Stats.WeaponDamageRange > 0f
            ? $"{Flat(s.Stats.WeaponDamage)} ± {Flat(s.Stats.WeaponDamageRange)}"
            : Flat(s.Stats.WeaponDamage));
        AddRow(section, Affix.Damage, "Damage", s => s.Stats.Damage, Pct, plus: true);
        AddRow(section, Affix.ElementalDamage, "Elemental Damage", s => s.Stats.ElementalDamage, Pct, plus: true);
        AddRow(section, Affix.FireDamage, "Fire Damage", s => s.Stats.FireDamage, Pct, plus: true);
        AddRow(section, Affix.ColdDamage, "Cold Damage", s => s.Stats.ColdDamage, Pct, plus: true);
        AddRow(section, Affix.LightningDamage, "Lightning Damage", s => s.Stats.LightningDamage, Pct, plus: true);
        AddRow(section, Affix.PoisonDamage, "Poison Damage", s => s.Stats.PoisonDamage, Pct, plus: true);

        section = AddSection(_statsLeft, "Attack");
        AddRow(section, Affix.AttackSpeed, "Attack Speed", s => s.Stats.AttackSpeed, value => value.ToString("0.00"));
        AddRow(section, Affix.WeaponReach, "Weapon Reach", s => s.Stats.WeaponReach, Flat);
        AddRow(section, Affix.CriticalChance, "Critical Chance", s => s.Stats.CriticalChance, Pct);
        AddRow(section, Affix.CriticalDamage, "Critical Damage", s => s.Stats.CriticalDamage, Pct, plus: true);
        AddRow(section, Affix.ArmorPierce, "Armor Pierce", s => s.Stats.ArmorPierce, Flat);
        AddRow(section, Affix.AreaOfEffect, "Area of Effect", s => s.Stats.AreaOfEffect, Pct, plus: true);
        AddRow(section, Affix.Knockback, "Knockback", s => s.Stats.Knockback, Pct, plus: true);

        section = AddSection(_statsLeft, "Resource");
        AddRow(section, Affix.CooldownReduction, "Cooldown Reduction", s => s.Stats.CooldownReduction, Pct);
        AddRow(section, Affix.ResourceCostReduction, "Resource Cost Reduction", s => s.Stats.ResourceCostReduction, Pct);
        AddRow(section, Affix.LifeOnHit, "Life on Hit", s => s.Stats.LifeOnHit, Flat);
        AddRow(section, Affix.ResourceOnHit, "Resource on Hit", s => s.Stats.ResourceOnHit, Flat);
        AddRow(section, Affix.ResourceOnCrit, "Resource on Crit", s => s.Stats.ResourceOnCrit, Flat);
        AddRow(section, Affix.ResourceSteal, "Resource Steal", s => s.Stats.ResourceSteal, Flat);

        section = AddSection(_statsLeft, "Projectiles");
        var projectiles = section.parent;   // Moved under the defense boxes below, so the two columns are about as tall
        AddRow(section, Affix.ProjectilePierces, "Pierce", s => s.Stats.Pierce, Whole);
        AddRow(section, Affix.ProjectileBounces, "Bounces", s => s.Stats.Bounces, Whole);
        AddRow(section, Affix.ProjectileSpeed, "Projectile Speed", s => s.Stats.ProjectileSpeed, Pct, plus: true);

        section = AddSection(_statsRight, "Defense");
        AddRow(section, Affix.Armor, "Armor", s => s.Armor.Value, Flat, s => WithMitigation(s.Armor.Value, ArmorMitigation(s)));
        AddRow(section, Affix.BlockChance, "Block Chance", s => s.Stats.BlockChance, Pct);
        AddRow(section, Affix.DodgeChance, "Dodge Chance", s => s.Stats.DodgeChance, Pct);
        AddRow(section, Affix.ProjectileDamageReduction, "Projectile Damage Reduction", s => s.Stats.ProjectileDamageReduction, Pct);
        AddRow(section, Affix.MeleeDamageReduction, "Melee Damage Reduction", s => s.Stats.MeleeDamageReduction, Pct);

        section = AddSection(_statsRight, "Resistances");
        AddRow(section, Affix.FireResistance, "Fire", s => s.Stats.FireResistance + s.Stats.AllResistance, Flat,
               s => Resistance(s, s.Stats.FireResistance));
        AddRow(section, Affix.ColdResistance, "Cold", s => s.Stats.ColdResistance + s.Stats.AllResistance, Flat,
               s => Resistance(s, s.Stats.ColdResistance));
        AddRow(section, Affix.LightningResistance, "Lightning", s => s.Stats.LightningResistance + s.Stats.AllResistance, Flat,
               s => Resistance(s, s.Stats.LightningResistance));
        AddRow(section, Affix.PoisonResistance, "Poison", s => s.Stats.PoisonResistance + s.Stats.AllResistance, Flat,
               s => Resistance(s, s.Stats.PoisonResistance));
        AddRow(section, Affix.AllResistance, "All Resistance", s => s.Stats.AllResistance, Flat, plus: true);

        section = AddSection(_statsRight, "Utility");
        AddRow(section, Affix.MovementSpeed, "Movement Speed", s => s.Stats.MovementSpeed, Pct, plus: true);
        AddRow(section, Affix.BuffDuration, "Buff Duration", s => s.Stats.BuffDuration, Pct, plus: true);
        AddRow(section, Affix.PickupRange, "Pickup Range", s => s.Stats.PickupRange, Flat, plus: true);

        _statsRight.Add(projectiles);
    }

    // A framed box with a title; its rows go in the returned element (the Vitals box lays them out in two columns)
    static VisualElement AddSection(VisualElement parent, string title, string extraClass = null)
    {
        var box = new VisualElement();
        box.AddToClassList("cp-box");
        if (extraClass != null) box.AddToClassList(extraClass);
        var label = new Label(title);
        label.AddToClassList("cp-box__title");
        box.Add(label);
        var rows = new VisualElement();
        rows.AddToClassList("cp-box__rows");
        box.Add(rows);
        parent.Add(box);
        return rows;
    }

    // The affix's icon, the name, the value, then the change while a picker option is previewed. Without text, the
    // value shows as format(number), with a + when plus and it isn't negative.
    void AddRow(VisualElement section, Affix affix, string name, Func<Snapshot, float> number, Func<float, string> format,
                Func<Snapshot, string> text = null, bool plus = false, Func<Snapshot, string> getName = null)
    {
        var row = new StatRow
        {
            FixedName = name,
            GetName = getName,
            Number = number,
            Format = format,
            Text = text ?? (s =>
            {
                float value = number(s);
                return (plus && value >= 0f ? "+" : "") + format(value);
            }),
        };

        row.Element = new VisualElement();
        row.Element.AddToClassList("cp-row");
        var icon = new VisualElement();
        icon.AddToClassList("cp-row__icon");
        var sprite = AffixIcons.Get(affix);
        if (sprite != null) icon.style.backgroundImage = new StyleBackground(sprite);
        row.Element.Add(icon);
        row.Name = new Label(name);
        row.Name.AddToClassList("cp-row__name");
        row.Value = new Label { enableRichText = true };
        row.Value.AddToClassList("cp-row__value");
        row.Delta = new Label();
        row.Delta.AddToClassList("cp-row__delta");
        row.Element.Add(row.Name);
        row.Element.Add(row.Value);
        row.Element.Add(row.Delta);
        section.Add(row.Element);
        _rows.Add(row);
    }

    string RowName(StatRow row) => row.GetName != null ? row.GetName(_snapshot) : row.FixedName;

    void RefreshStats()
    {
        TakeSnapshot();
        string header = _snapshot.HasPlayer ? $"{_snapshot.Class}\nLevel {_snapshot.Level}" : "No character";
        if (_header.text != header) _header.text = header;

        bool previewing = _previewing && CanPreview;
        var preview = previewing ? Preview(_snapshot, _previewCurrent, _previewChanged) : default;
        foreach (var row in _rows)
        {
            string value = NoValue, delta = "";
            bool changed = false, better = false;
            if (_snapshot.HasPlayer)
            {
                value = row.Text(_snapshot);
                if (previewing)
                {
                    float before = row.Number(_snapshot), after = row.Number(preview);
                    string beforeText = row.Format(before), afterText = row.Format(after);
                    if (beforeText != afterText)
                    {
                        changed = true;
                        better = after > before;
                        value = $"{beforeText} → {Colored(better, afterText)}";
                        delta = Delta(row, before, after);
                    }
                    else if (row.Text(preview) != value)
                    {
                        // Only the rest of the text changed, e.g. the weapon damage range
                        changed = true;
                        value = $"{value} → {row.Text(preview)}";
                    }
                }
            }

            SetText(row.Name, ref row.ShownName, RowName(row));
            SetText(row.Value, ref row.ShownValue, value);
            SetText(row.Delta, ref row.ShownDelta, delta);
            row.Element.EnableInClassList(RowChangedClass, changed);
            row.Delta.EnableInClassList(DeltaBetterClass, changed && better);
            row.Delta.EnableInClassList(DeltaWorseClass, changed && !better);
        }
    }

    static void SetText(Label label, ref string shown, string text)
    {
        if (text == shown) return;
        label.text = text;
        shown = text;
    }

    void TakeSnapshot()
    {
        _snapshot.HasPlayer = false;
        var world = World.DefaultGameObjectInjectionWorld;
        var characterManager = CharacterManager.For(PlayerIndex);
        if (world == null || !world.IsCreated || characterManager == null) return;

        var entityManager = world.EntityManager;
        var player = characterManager.Player;
        if (player == Entity.Null || !entityManager.Exists(player) || !entityManager.HasComponent<CalculatedStats>(player)) return;

        _snapshot.HasPlayer = true;
        _snapshot.Stats = entityManager.GetComponentData<CalculatedStats>(player).Value;
        _snapshot.Health = Get<Health>(entityManager, player);
        _snapshot.Resource = Get<Resource>(entityManager, player);
        _snapshot.Armor = Get<Armor>(entityManager, player);
        _snapshot.Level = Get<Level>(entityManager, player).Value;
        _snapshot.Class = Get<UnitClass>(entityManager, player).Type;
        _snapshot.ResourceType = Get<UnitResource>(entityManager, player).Type;

        using var combatQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatConfig>());
        _snapshot.HasCombatConfig = combatQuery.CalculateEntityCount() == 1;
        if (_snapshot.HasCombatConfig) _snapshot.Combat = combatQuery.GetSingleton<CombatConfig>();
    }

    static T Get<T>(EntityManager entityManager, Entity entity) where T : unmanaged, IComponentData =>
        entityManager.HasComponent<T>(entity) ? entityManager.GetComponentData<T>(entity) : default;

    // Same math as FinalizeStatsSystem / CalculateDamageSystem
    static float? ArmorMitigation(in Snapshot snapshot)
    {
        if (!snapshot.HasCombatConfig) return null;
        return CombatConfig.PhysicalResistance(snapshot.Armor.Value, snapshot.Armor.PhysicalResistanceMultiplier, 0f, snapshot.Combat.ArmorConstant);
    }

    static string Resistance(in Snapshot snapshot, float resistance)
    {
        float total = resistance + snapshot.Stats.AllResistance;
        float? mitigation = snapshot.HasCombatConfig
            ? CombatConfig.ElementalMitigation(total, snapshot.Combat.ElementalResistanceConstant)
            : null;
        return WithMitigation(total, mitigation);
    }

    static string WithMitigation(float value, float? mitigation) =>
        mitigation.HasValue ? $"{Flat(value)} ({Pct(mitigation.Value)})" : Flat(value);

    static string ResourceName(ResourceType type) => type == ResourceType.None ? "Resource" : type.ToString();

    static string Flat(float value) => value.ToString("0.#");

    static string Whole(float value) => value.ToString("0");

    static string Pct(float fraction) => (fraction * 100f).ToString("0.#") + "%";
}
