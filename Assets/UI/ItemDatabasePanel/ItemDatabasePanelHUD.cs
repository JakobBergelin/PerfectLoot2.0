using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Equipment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// The item collection, toggled with the ItemDatabase action (L): one row per item kind with a tile per rarity
/// (Normal/Magic/Rare side by side; Legendary/Unique have one), filter chips, pages, and a detail pane with what the
/// hovered tile can roll. Clicking a found tile opens it in the Item Vault, which the ItemReview action (J) opens on
/// the dropped items waiting: one kind and rarity at a time, its dropped item on top and its slots below (a card per
/// copy with who wears it, its star and tags; empty slots; locked slots bought with gold), with the buttons for the
/// dropped item joined to each slot, and the kind and rarity's own tokens (one per copy salvaged with the trash
/// button). Equipping happens in the character panel. PanelSettings has no theme, so all controls are plain elements
/// styled by ItemDatabasePanel.uss. One for both players: whoever opens it has it (their buttons, focus and inventory)
/// until they close it; the other player can't open it meanwhile.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public class ItemDatabasePanelHUD : MonoBehaviour
{
    const string VaultClass = "idb-panel--vault";
    const string WaitingClass = "idb-vault-chip--waiting";
    const string ComparedClass = "idb-card--compared";
    const string ActionOffClass = "idb-action--off";
    const string CountFullClass = "idb-tile__count--full";
    const string HiddenClass = "idb-root--hidden";
    const string AffixPopupVisibleClass = "idb-affix-popup--visible";
    const string ChipClass = "idb-chip";
    const string ChipSelectedClass = "idb-chip--selected";
    const string ChipDisabledClass = "idb-chip--disabled";
    const string MissingClass = "idb-tile--missing";
    const string SelectedClass = "idb-tile--selected";
    const int RowsPerPage = 10;

    static readonly Color EmptyBorder = new Color32(58, 63, 75, 255);
    static readonly Color IconColor = new Color32(242, 242, 242, 255);
    static readonly Color LockColor = new Color32(110, 116, 130, 255);
    static readonly Rarity[] FilterRarities = { Rarity.Normal, Rarity.Magic, Rarity.Rare, Rarity.Legendary, Rarity.Unique };
    static readonly ItemType[] FilterSlots = (ItemType[])Enum.GetValues(typeof(ItemType));
    static readonly Affix[] FilterAffixes = (Affix[])Enum.GetValues(typeof(Affix));

    enum FoundFilter { All, Found, NotFound }

    class TileView
    {
        public ItemDatabase.Entry Entry;
        public VisualElement Element;
        public VisualElement Icon;
        public Label Mystery;
        public Label Equipped;
        public Label Count;
        public VisualElement Star;
    }

    // One item kind: its name and a tile per rarity
    class RowView
    {
        public VisualElement Element;
        public readonly List<TileView> Tiles = new List<TileView>();
    }

    // Chips where exactly one is selected (index 0 is "All")
    class ChipGroup
    {
        public readonly List<Label> Chips = new List<Label>();
        public int Selected;

        public void Select(int index)
        {
            Selected = index;
            for (int i = 0; i < Chips.Count; i++) Chips[i].EnableInClassList(ChipSelectedClass, i == index);
        }
    }

    PanelRenderer _panelRenderer;
    bool _bound;
    int _boundVersion = -1;
    bool _open;
    bool _dirty = true;

    VisualElement _root, _panel;
    Label _title, _count, _hint, _vaultChip;
    VisualElement _rowContainer;
    Label _prevPage, _nextPage, _pageLabel;
    Label _detailTitle, _detailSubtitle, _detailBody, _detailDrop;
    VisualElement _detailRolls;
    VisualElement _affixPopup;
    readonly List<RowView> _rows = new List<RowView>();
    ItemDatabase _builtFor;
    TileView _shown;            // The tile the detail pane shows (hovered or focused last)
    int _page;

    // Item Vault
    bool _inVault;
    ItemKey? _vaultKey;         // The kind and rarity opened from the collection; null follows the dropped items
    string _compareGuid;        // The slot's copy the dropped item is compared with (hovered last)
    Label _vaultHeading, _vaultQueue, _vaultMessage, _dropButton;
    VisualElement _vaultTokens, _vaultTop, _vaultSlots;
    VisualElement _dropBody;    // The dropped item's stats, refilled when another slot is hovered
    readonly List<(VisualElement Card, Item Copy)> _slotCards = new List<(VisualElement, Item)>();

    // Filters
    ChipGroup _slotChips, _rarityChips, _foundChips;
    Label _equippedChip, _affixChip;
    bool _equippedOnly, _favoritesOnly;
    ItemTag _tagFilter;
    Affix? _affix;
    TextField _searchField;

    ItemDatabase _subscribedDatabase;
    InventoryManager _subscribedInventory;
    AccountManager _subscribedAccount;

    // The player who has it open (or had it last)
    int _owner;
    readonly System.Action<object>[] _openChanged = new System.Action<object>[GameInput.MaxPlayers];

    PlayerMenus Menus => MenuPanels.For(_owner);
    PlayerNav Nav => UiNav.For(_owner);

    void Awake()
    {
        if (GameInput.Actions.asset.FindAction("Player/ItemDatabase") == null || GameInput.Actions.asset.FindAction("Player/ItemReview") == null)
            Debug.LogWarning("ItemDatabasePanelHUD: no Player/ItemDatabase or Player/ItemReview input action. Reimport InputSystem_Actions.inputactions.", this);
    }

    void OnEnable()
    {
        _instance = this;
        _panelRenderer = GetComponent<PanelRenderer>();
        _panelRenderer.RegisterUIReloadCallback(OnUIReload);
        // In every player's tabs; another of the owner's panels opening closes it
        for (int i = 0; i < GameInput.MaxPlayers; i++)
        {
            int player = i;
            _openChanged[i] = openPanel => OnMenuOpenChanged(player, openPanel);
            MenuPanels.For(i).OpenChanged += _openChanged[i];
            MenuPanels.For(i).AddTab(this, MenuTab.ItemDatabase, open => SetOpenBy(player, open));
        }
    }

    void OnDisable()
    {
        if (_instance == this) _instance = null;
        for (int i = 0; i < GameInput.MaxPlayers; i++)
        {
            MenuPanels.For(i).RemoveTab(this);
            MenuPanels.For(i).OpenChanged -= _openChanged[i];
        }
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

        _bound = Bind(root);
        _boundVersion = version;
        if (_bound) SetOpen(_open);
    }

    bool Bind(VisualElement root)
    {
        _root = root.Q<VisualElement>("itemDatabaseRoot");
        _panel = root.Q<VisualElement>("panel");
        _title = root.Q<Label>("title");
        _count = root.Q<Label>("count");
        _hint = root.Q<Label>("hint");
        _vaultChip = root.Q<Label>("vaultChip");
        var filters = root.Q<VisualElement>("filters");
        _rowContainer = root.Q<VisualElement>("rows");
        _prevPage = root.Q<Label>("prevPage");
        _nextPage = root.Q<Label>("nextPage");
        _pageLabel = root.Q<Label>("pageLabel");
        _detailTitle = root.Q<Label>("detailTitle");
        _detailSubtitle = root.Q<Label>("detailSubtitle");
        _detailDrop = root.Q<Label>("detailDrop");
        _detailRolls = root.Q<VisualElement>("detailRolls");
        _detailBody = root.Q<Label>("detailBody");
        _affixPopup = root.Q<VisualElement>("affixPopup");
        _vaultHeading = root.Q<Label>("vaultHeading");
        _vaultQueue = root.Q<Label>("vaultQueue");
        _vaultMessage = root.Q<Label>("vaultMessage");
        _dropButton = root.Q<Label>("dropButton");
        _vaultTokens = root.Q<VisualElement>("vaultTokens");
        _vaultTop = root.Q<VisualElement>("vaultTop");
        _vaultSlots = root.Q<VisualElement>("vaultSlots");
        var vaultBack = root.Q<Label>("vaultBack");
        if (_root == null || _panel == null || _title == null || _count == null || _hint == null || _vaultChip == null || filters == null ||
            _rowContainer == null || _prevPage == null || _nextPage == null || _pageLabel == null || _detailTitle == null ||
            _detailSubtitle == null || _detailDrop == null || _detailRolls == null || _detailBody == null || _affixPopup == null || _vaultHeading == null ||
            _vaultQueue == null || _vaultMessage == null || _dropButton == null || _vaultTokens == null || _vaultTop == null ||
            _vaultSlots == null || vaultBack == null)
        {
            Debug.LogError("ItemDatabasePanelHUD: ItemDatabasePanel.uxml is missing elements. Is it the Panel Renderer's Source Asset?", this);
            return false;
        }

        UiNav.Register(_root);
        if (_panel.Q(className: "nav-hint") == null) UiNav.Hint(_panel, "A Select · LT/RT Pages · LB/RB Panels · B Back");
        BuildFilters(filters);
        BuildAffixPopup();
        _prevPage.RegisterCallback<ClickEvent>(_ => SetPage(_page - 1));
        _nextPage.RegisterCallback<ClickEvent>(_ => SetPage(_page + 1));
        _dropButton.RegisterCallback<ClickEvent>(_ => DropInVault());
        UiNav.Clickable(_dropButton, DropInVault);
        _detailDrop.RegisterCallback<ClickEvent>(_ => DropShown());
        Action toDrops = () => OpenVault(null);
        _vaultChip.RegisterCallback<ClickEvent>(_ => toDrops());
        UiNav.Clickable(_vaultChip, toDrops);
        vaultBack.RegisterCallback<ClickEvent>(_ => SetVault(false));
        UiNav.Clickable(vaultBack, () => SetVault(false));
        // The wheel flips pages
        _rowContainer.RegisterCallback<WheelEvent>(evt => SetPage(_page + (evt.delta.y > 0 ? 1 : -1)));

        _rows.Clear();
        _builtFor = null;
        _shown = null;
        ShowDetail(null);
        SetVault(_inVault);
        _dirty = true;
        return true;
    }

    void Update()
    {
        // Any player's toggle (typing an "l" into the search field doesn't count)
        // J opens it on the Item Vault (or closes the vault it's on)
        for (int i = 0; i < GameInput.PlayerCount; i++)
        {
            var menus = MenuPanels.For(i);
            var actions = GameInput.For(i).Actions.asset;
            if (menus.TogglePressed(actions.FindAction("Player/ItemDatabase")))
                SetOpenBy(i, !_open);
            else if (menus.TogglePressed(actions.FindAction("Player/ItemReview")))
                ToggleVault(i);
        }

        if (!_bound || !_open) return;

        // Esc (or B) leaves the search field first, then closes the affix picker, then the vault, then the panel
        if (Menus.BackPressed)
        {
            if (Menus.IsTyping) _searchField.Blur();
            else if (_affixPopup.ClassListContains(AffixPopupVisibleClass)) ShowAffixPopup(false);
            else if (_inVault) SetVault(false);
            else SetOpen(false);
            return;
        }
        if (Menus.PagePressed != 0 && !_inVault) TurnPage(Menus.PagePressed);

        Subscribe();
        if (_dirty) Refresh();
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
        if (open) _owner = player;
        SetOpen(open);
    }

    void SetOpen(bool open)
    {
        _open = open;
        Menus.SetOpen(this, open);
        if (!_bound) return;
        // A hidden field keeps focus (and IsTyping) unless it's blurred
        if (!open) _searchField?.Blur();
        if (!open) SetVault(false);
        _root.EnableInClassList(HiddenClass, !open);
        ShowAffixPopup(false);
        if (open) Nav.Register(_root);
        Nav.SetScope(this, _panel, open);
        _dirty = true;
    }

    // The database and inventory may not exist yet when this is enabled (and the inventory changes with the scene)
    void Subscribe()
    {
        var database = AccountManager.Instance != null ? AccountManager.Instance.Items : null;
        if (database != _subscribedDatabase)
        {
            if (_subscribedDatabase != null) _subscribedDatabase.ItemChanged -= OnItemChanged;
            _subscribedDatabase = database;
            if (database != null) database.ItemChanged += OnItemChanged;
            _dirty = true;
        }

        var inventory = InventoryManager.For(_owner);
        if (inventory != _subscribedInventory)
        {
            if (_subscribedInventory != null) _subscribedInventory.StatsChanged -= OnInventoryChanged;
            _subscribedInventory = inventory;
            if (inventory != null) inventory.StatsChanged += OnInventoryChanged;
            _dirty = true;
        }

        var account = AccountManager.Instance;
        if (account != _subscribedAccount)
        {
            UnsubscribeAccount();
            _subscribedAccount = account;
            if (account != null)
            {
                account.PendingDropsChanged += OnAccountChanged;
                account.GoldChanged += OnAccountChanged;
            }
            _dirty = true;
        }
    }

    void Unsubscribe()
    {
        if (_subscribedDatabase != null) _subscribedDatabase.ItemChanged -= OnItemChanged;
        if (_subscribedInventory != null) _subscribedInventory.StatsChanged -= OnInventoryChanged;
        UnsubscribeAccount();
        _subscribedDatabase = null;
        _subscribedInventory = null;
    }

    void UnsubscribeAccount()
    {
        if (_subscribedAccount != null)
        {
            _subscribedAccount.PendingDropsChanged -= OnAccountChanged;
            _subscribedAccount.GoldChanged -= OnAccountChanged;
        }
        _subscribedAccount = null;
    }

    void OnItemChanged(ItemKey key) => _dirty = true;
    void OnInventoryChanged(StatSummary summary) => _dirty = true;
    void OnAccountChanged() => _dirty = true;

    // ---------- Filters ----------

    void BuildFilters(VisualElement container)
    {
        container.Clear();

        var row = AddFilterRow(container, "Slot");
        _slotChips = AddChipGroup(row, "All", FilterSlots.Select(slot => slot.ToString()));

        row = AddFilterRow(container, "Rarity");
        _rarityChips = AddChipGroup(row, "All", FilterRarities.Select(rarity => rarity.ToString()));
        for (int i = 0; i < FilterRarities.Length; i++)
        {
            var color = RarityColors.Get(FilterRarities[i]) ?? Color.white;
            _rarityChips.Chips[i + 1].style.borderBottomColor = color;
            _rarityChips.Chips[i + 1].style.borderBottomWidth = 3;
        }

        row = AddFilterRow(container, "Show");
        _foundChips = AddChipGroup(row, "All", new[] { "Found", "Not found" });

        AddSpacer(row);
        _equippedChip = AddChip(row, "Equipped only", () =>
        {
            _equippedOnly = !_equippedOnly;
            _equippedChip.EnableInClassList(ChipSelectedClass, _equippedOnly);
            FiltersChanged();
        });

        // Marks: entries with a copy that's a favorite and has every picked tag
        AddSpacer(row);
        Label favoriteChip = null;
        favoriteChip = AddChip(row, "", () =>
        {
            _favoritesOnly = !_favoritesOnly;
            favoriteChip.EnableInClassList(ChipSelectedClass, _favoritesOnly);
            FiltersChanged();
        });
        favoriteChip.Add(ItemMarks.Star(true));
        favoriteChip.AddToClassList("idb-chip--icon");
        foreach (var tag in ItemTags.All)
        {
            var value = tag;
            Label tagChip = null;
            tagChip = AddChip(row, "", () =>
            {
                _tagFilter ^= value;
                tagChip.EnableInClassList(ChipSelectedClass, (_tagFilter & value) != 0);
                FiltersChanged();
            });
            tagChip.Add(ItemMarks.TagIcon(value, true));
            tagChip.AddToClassList("idb-chip--icon");
        }

        AddSpacer(row);
        _affixChip = AddChip(row, "", () => ShowAffixPopup(!_affixPopup.ClassListContains(AffixPopupVisibleClass)));
        UpdateAffixChip();

        AddSpacer(row);
        var searchTitle = new Label("Search");
        searchTitle.AddToClassList("idb-filter-title");
        row.Add(searchTitle);
        _searchField = new TextField();
        _searchField.AddToClassList("idb-search");
        _searchField.RegisterValueChangedCallback(_ => FiltersChanged());
        MenuPanels.TrackTyping(_searchField);
        row.Add(_searchField);
    }

    static VisualElement AddFilterRow(VisualElement container, string title)
    {
        var row = new VisualElement();
        row.AddToClassList("idb-filter-row");
        var label = new Label(title);
        label.AddToClassList("idb-filter-title");
        row.Add(label);
        container.Add(row);
        return row;
    }

    static void AddSpacer(VisualElement row)
    {
        var spacer = new VisualElement();
        spacer.AddToClassList("idb-filter-spacer");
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

    ChipGroup AddChipGroup(VisualElement row, string all, IEnumerable<string> options)
    {
        var group = new ChipGroup();
        int index = 0;
        foreach (var text in new[] { all }.Concat(options))
        {
            int chipIndex = index++;
            group.Chips.Add(AddChip(row, text, () => { group.Select(chipIndex); FiltersChanged(); }));
        }
        group.Select(0);
        return group;
    }

    void BuildAffixPopup()
    {
        _affixPopup.Clear();
        AddChip(_affixPopup, "Any affix", () => PickAffix(null));
        foreach (var affix in FilterAffixes)
        {
            var value = affix;
            AddChip(_affixPopup, ItemText.AffixName(affix), () => PickAffix(value));
        }
    }

    void ShowAffixPopup(bool show)
    {
        if (_affixPopup == null) return;
        if (show)
        {
            // Under the Affix chip, in the root's coordinates
            var position = _affixChip.ChangeCoordinatesTo(_root, new Vector2(0f, _affixChip.layout.height + 4f));
            _affixPopup.style.left = position.x;
            _affixPopup.style.top = position.y;
        }
        bool was = _affixPopup.ClassListContains(AffixPopupVisibleClass);
        _affixPopup.EnableInClassList(AffixPopupVisibleClass, show);
        _affixChip?.EnableInClassList(ChipSelectedClass, show || _affix != null);
        // A controller picks in the popup until it closes, then is back on the Affix chip
        if (show == was) return;
        Nav.SetScope(_affixPopup, _affixPopup, show);
        if (show) Nav.FocusFirstOf(_affixPopup.Children());
    }

    void PickAffix(Affix? affix)
    {
        _affix = affix;
        UpdateAffixChip();
        ShowAffixPopup(false);
        FiltersChanged();
    }

    void UpdateAffixChip()
    {
        _affixChip.text = $"Affix: {(_affix != null ? ItemText.AffixName(_affix.Value) : "Any")} ▾";
        _affixChip.EnableInClassList(ChipSelectedClass, _affix != null);
    }

    void FiltersChanged()
    {
        _page = 0;
        _dirty = true;
    }

    bool Matches(ItemDatabase.Entry entry)
    {
        var key = entry.Key;
        if (_slotChips.Selected > 0 && key.BaseItem.ItemType != FilterSlots[_slotChips.Selected - 1]) return false;
        if (_rarityChips.Selected > 0 && key.Rarity != FilterRarities[_rarityChips.Selected - 1]) return false;

        var found = (FoundFilter)_foundChips.Selected;
        if (found == FoundFilter.Found && entry.IsEmpty) return false;
        if (found == FoundFilter.NotFound && !entry.IsEmpty) return false;

        // Only found items match an affix (one they can roll): unfound ones don't give their possible affixes away
        if (_affix != null && (entry.IsEmpty || !ItemText.CanRoll(entry.Key, _affix.Value))) return false;
        if (_equippedOnly && !entry.Copies.Any(IsEquippedByOwner)) return false;
        if ((_favoritesOnly || _tagFilter != ItemTag.None) &&
            !entry.Copies.Any(item => (!_favoritesOnly || item.Favorite) && (item.Tags & _tagFilter) == _tagFilter)) return false;

        var search = _searchField.value?.Trim();
        if (!string.IsNullOrEmpty(search) && (key.BaseItem.Name ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return true;
    }

    // ---------- Rows, tiles and pages ----------

    void SetPage(int page)
    {
        if (page == _page) return;
        _page = page;
        _dirty = true;
    }

    // LT/RT: the page before or after; with a controller, focus goes to the new page's first tile
    void TurnPage(int step)
    {
        SetPage(_page + step);
        Refresh();
        var shown = new List<VisualElement>();
        foreach (var row in _rows)
            if (row.Element.style.display == DisplayStyle.Flex)
                foreach (var tile in row.Tiles) shown.Add(tile.Element);
        Nav.FocusFirstOf(shown);
    }

    void Refresh()
    {
        _dirty = false;
        var database = _subscribedDatabase;
        if (database == null)
        {
            _count.text = "No AccountManager";
            return;
        }

        // The chip to the dropped items: in the collection always, in the vault while it shows another kind than the
        // oldest drop's
        var drop = _subscribedAccount != null ? _subscribedAccount.NextDrop : null;
        int waiting = _subscribedAccount != null ? _subscribedAccount.PendingDrops.Count : 0;
        bool showsDrop = _inVault && drop != null && VaultKey == drop.Key;
        _vaultChip.text = _inVault ? $"Dropped items ({waiting})" : waiting > 0 ? $"Item Vault ({waiting})" : "Item Vault";
        _vaultChip.style.display = !_inVault || (waiting > 0 && !showsDrop) ? DisplayStyle.Flex : DisplayStyle.None;
        _vaultChip.EnableInClassList(WaitingClass, waiting > 0);
        if (_inVault)
        {
            RefreshVault();
            return;
        }
        if (database != _builtFor || CountTiles() != database.Entries.Count) BuildRows(database);

        // Rows with at least one matching tile, paged; non-matching tiles keep their space so columns line up
        var shownRows = new List<RowView>();
        int found = 0, total = 0, shownTiles = 0;
        foreach (var row in _rows)
        {
            bool any = false;
            foreach (var tile in row.Tiles)
            {
                RefreshTile(tile);
                bool match = Matches(tile.Entry);
                tile.Element.style.visibility = match ? Visibility.Visible : Visibility.Hidden;
                any |= match;
                if (match) shownTiles++;
                if (!tile.Entry.IsEmpty) found++;
                total++;
            }
            row.Element.style.display = DisplayStyle.None;
            if (any) shownRows.Add(row);
        }

        int pages = Mathf.Max(1, Mathf.CeilToInt(shownRows.Count / (float)RowsPerPage));
        _page = Mathf.Clamp(_page, 0, pages - 1);
        for (int i = _page * RowsPerPage; i < Mathf.Min(shownRows.Count, (_page + 1) * RowsPerPage); i++)
            shownRows[i].Element.style.display = DisplayStyle.Flex;

        _pageLabel.text = $"Page {_page + 1} / {pages}";
        _prevPage.EnableInClassList(ChipDisabledClass, _page == 0);
        _nextPage.EnableInClassList(ChipDisabledClass, _page >= pages - 1);
        _count.text = $"{found} / {total} found   ·   {shownTiles} shown";

        if (_shown != null) ShowDetail(_shown);
    }

    int CountTiles() => _rows.Sum(row => row.Tiles.Count);

    void BuildRows(ItemDatabase database)
    {
        _rowContainer.Clear();
        _rows.Clear();
        _builtFor = database;
        _shown = null;
        ShowDetail(null);

        // Entries are sorted by slot, name and rarity, so each kind's entries are next to each other
        foreach (var group in database.Entries.GroupBy(entry => entry.Key.BaseItem))
        {
            var row = new RowView { Element = new VisualElement() };
            row.Element.AddToClassList("idb-row");
            var name = new Label($"{group.Key.Name}\n<size=11><color=#A8ADB8>{group.Key.ItemType}</color></size>")
                { pickingMode = PickingMode.Ignore };
            name.AddToClassList("idb-row__name");
            row.Element.Add(name);

            foreach (var entry in group)
            {
                var tile = BuildTile(entry);
                row.Element.Add(tile.Element);
                row.Tiles.Add(tile);
            }
            _rowContainer.Add(row.Element);
            _rows.Add(row);
        }
    }

    TileView BuildTile(ItemDatabase.Entry entry)
    {
        var tile = new TileView { Entry = entry, Element = new VisualElement() };
        tile.Element.AddToClassList("idb-tile");

        tile.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
        tile.Icon.AddToClassList("idb-tile__icon");
        tile.Mystery = new Label("?") { pickingMode = PickingMode.Ignore };
        tile.Mystery.AddToClassList("idb-tile__mystery");
        tile.Icon.Add(tile.Mystery);

        var rarityColor = RarityColors.Get(entry.Key.Rarity) ?? Color.white;
        var rarity = new Label(entry.Key.Rarity.ToString()) { pickingMode = PickingMode.Ignore };
        rarity.AddToClassList("idb-tile__rarity");
        rarity.style.color = rarityColor;

        tile.Equipped = new Label("E") { pickingMode = PickingMode.Ignore };
        tile.Equipped.AddToClassList("idb-tile__equipped");

        tile.Count = new Label { pickingMode = PickingMode.Ignore };
        tile.Count.AddToClassList("idb-tile__count");
        tile.Star = ItemMarks.Star(true);
        tile.Star.AddToClassList("idb-tile__star");

        tile.Element.Add(tile.Icon);
        tile.Element.Add(rarity);
        tile.Element.Add(tile.Equipped);
        tile.Element.Add(tile.Count);
        tile.Element.Add(tile.Star);

        var border = RarityColors.Get(entry.Key.Rarity) ?? EmptyBorder;
        tile.Element.style.borderTopColor = border;
        tile.Element.style.borderBottomColor = border;
        tile.Element.style.borderLeftColor = border;
        tile.Element.style.borderRightColor = border;

        // Hover (or controller focus) shows it in the detail pane; a click opens a found one in the Item Vault
        UiNav.Hover(tile.Element, () => ShowDetail(tile), () => { });
        Action open = () =>
        {
            if (!tile.Entry.IsEmpty) OpenVault(tile.Entry.Key);
        };
        tile.Element.RegisterCallback<ClickEvent>(_ => open());
        UiNav.Clickable(tile.Element, open);
        return tile;
    }

    void RefreshTile(TileView tile)
    {
        bool found = !tile.Entry.IsEmpty;
        tile.Element.EnableInClassList(MissingClass, !found);
        tile.Mystery.style.display = found ? DisplayStyle.None : DisplayStyle.Flex;

        var icon = found ? tile.Entry.Key.BaseItem.Icon : null;
        tile.Icon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);

        bool equipped = tile.Entry.Copies.Any(IsEquippedByOwner);
        tile.Equipped.style.display = equipped ? DisplayStyle.Flex : DisplayStyle.None;

        // Copies against the slots, once any are found; a star when one of them is a favorite
        tile.Count.text = found ? $"{tile.Entry.Copies.Count}/{tile.Entry.Cap}" : "";
        tile.Count.EnableInClassList(CountFullClass, tile.Entry.IsFull);
        tile.Star.style.display = tile.Entry.Copies.Any(item => item.Favorite) ? DisplayStyle.Flex : DisplayStyle.None;
    }

    bool IsEquippedByOwner(Item item) => _subscribedInventory != null && _subscribedInventory.SlotWith(item.Guid) != null;

    // ---------- Detail ----------

    // What the tile's kind and rarity can roll (once found: unfound items don't give their affixes away) and where it drops
    void ShowDetail(TileView tile)
    {
        if (_detailTitle == null) return;
        _shown?.Element.RemoveFromClassList(SelectedClass);
        _shown = tile;
        _shown?.Element.AddToClassList(SelectedClass);
        _detailRolls.Clear();
        if (tile == null)
        {
            _detailTitle.text = "";
            _detailSubtitle.text = "";
            _detailDrop.style.display = DisplayStyle.None;
            _detailBody.text = "Point at an item to see what it can roll. Click one you've found to open it in the Item Vault.";
            return;
        }

        var entry = tile.Entry;
        _detailTitle.text = entry.Key.BaseItem.Name;
        _detailTitle.style.color = RarityColors.Get(entry.Key.Rarity) ?? Color.white;
        _detailSubtitle.text = $"{entry.Key.Rarity} {entry.Key.BaseItem.TypeName}";
        _detailDrop.style.display = AccountManager.DevTools ? DisplayStyle.Flex : DisplayStyle.None;

        var sb = new StringBuilder();
        if (entry.IsEmpty) sb.AppendLine("Not found yet.\n");
        else ItemStatRows.FillPossible(_detailRolls, entry.Key);
        sb.AppendLine("<b>Drops from</b>");
        var sources = AccountManager.Instance != null ? AccountManager.Instance.SourcesOf(entry.Key.BaseItem) : null;
        sb.Append(sources != null && sources.Count > 0 ? string.Join("\n", sources) : "Unknown");
        if (!entry.IsEmpty) sb.Append($"\n\n<color={ItemText.RangeColor}>Click to open it in the Item Vault</color>");
        _detailBody.text = sb.ToString();
    }

    // ---------- Item Vault ----------

    static ItemDatabasePanelHUD _instance;

    /// <summary>The menu bar's Item Vault button (and J): opens the vault on the dropped items for this player, or closes it.</summary>
    public static void ToggleVault(int player)
    {
        var panel = _instance;
        if (panel == null || !panel._bound) return;
        bool close = panel._open && panel._inVault;
        panel.SetOpenBy(player, !close);
        if (!close && panel._open && panel._owner == player) panel.OpenVault(null);
    }

    public static bool IsVaultOpenFor(int player) => _instance != null && _instance._open && _instance._inVault && _instance._owner == player;

    // The kind and rarity the vault shows: the one opened from the collection, else the oldest drop's
    ItemKey? VaultKey => _vaultKey ?? (_subscribedAccount != null ? _subscribedAccount.NextDrop?.Key : null);

    // A kind and rarity from the collection, or null for the dropped items
    void OpenVault(ItemKey? key)
    {
        _vaultKey = key;
        SetVault(true);
    }

    void SetVault(bool inVault)
    {
        _inVault = inVault;
        if (!inVault) _vaultKey = null;
        _compareGuid = null;
        _panel?.EnableInClassList(VaultClass, inVault);
        if (_title != null) _title.text = inVault ? "Item Vault" : "Item Collection";
        if (_hint != null) _hint.text = inVault ? "Esc back to the collection · J to close" : "Press L to close · J for the Item Vault";
        ShowAffixPopup(false);
        _dirty = true;
    }

    // One kind and rarity: its tokens, the dropped item (or what it can roll) on top, and its slots below
    void RefreshVault()
    {
        var account = _subscribedAccount;
        var drop = account != null ? account.NextDrop : null;
        int waiting = account != null ? account.PendingDrops.Count : 0;
        var key = VaultKey;
        var entry = key != null ? _subscribedDatabase.EntryOf(key.Value) : null;

        _vaultTop.Clear();
        _vaultSlots.Clear();
        _vaultTokens.Clear();
        _slotCards.Clear();
        _dropBody = null;
        _dropButton.style.display = entry != null && AccountManager.DevTools ? DisplayStyle.Flex : DisplayStyle.None;
        if (entry == null)
        {
            _vaultHeading.text = "No dropped items";
            _vaultHeading.style.color = StyleKeyword.Null;
            _vaultQueue.text = "";
            _vaultTokens.style.display = DisplayStyle.None;
            ShowVaultMessage("Items you find wait here until you decide what to do with them. Click a found item in the collection to see its slots.");
            return;
        }

        bool canChange = GameArea.CanChangeLoadout;
        var shownDrop = drop != null && drop.Key == key.Value ? drop : null;
        bool deciding = shownDrop != null && shownDrop.Kind == AccountManager.DropKind.Compare;

        _vaultHeading.text = $"{key.Value.BaseItem.Name}  ·  {key.Value.Rarity}";
        _vaultHeading.style.color = RarityColors.Get(key.Value.Rarity) ?? Color.white;
        _vaultQueue.text = shownDrop == null ? "" : waiting > 1 ? $"Dropped item 1 of {waiting}" : "Dropped item";
        _vaultTokens.style.display = DisplayStyle.Flex;
        _vaultTokens.tooltip = $"{key.Value.BaseItem.Name} {key.Value.Rarity} tokens: one for each one you trash";
        _vaultTokens.Add(ItemMarks.Token(key.Value));
        var tokenCount = new Label($"× {entry.Tokens}") { pickingMode = PickingMode.Ignore };
        tokenCount.AddToClassList("idb-vault__token-count");
        _vaultTokens.Add(tokenCount);
        ShowVaultMessage(deciding && !canChange ? "Dropped items can be placed in town or at difficulty 1." : null);

        // The copy the dropped item is compared with: the one hovered last, else the first
        var compared = deciding ? entry.Copies.FirstOrDefault(copy => copy.Guid == _compareGuid) ?? entry.Copies.FirstOrDefault() : null;

        // Top: the dropped item with its trash button (or OK for a first find), else what this kind and rarity can roll
        if (shownDrop != null)
        {
            bool first = shownDrop.Kind == AccountManager.DropKind.NewItem;
            var card = CreateCard(first ? "New find: it's in your first slot" : "Dropped", shownDrop.Item, compared, out _dropBody, compact: true);
            var actions = AddSlot(_vaultTop, card, isNew: true);
            if (first) AddTextAction(actions, "OK", true, true, null, () => account.KeepDrop());
            else AddTrashAction(actions, canChange ? null : "Only in town or at difficulty 1", () => account.SalvageDrop(),
                                "Trash the dropped item for a token");
        }
        else
        {
            var card = CreateCard("Possible rolls", null, null, out var body);
            var rarityColor = RarityColors.Get(key.Value.Rarity) ?? Color.white;
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = rarityColor;
            card.Q<Label>(className: "idb-card__title").text = key.Value.BaseItem.Name;
            card.Q<Label>(className: "idb-card__title").style.color = rarityColor;
            card.Q<Label>(className: "idb-card__subtitle").text = $"{key.Value.Rarity} {key.Value.BaseItem.TypeName}";
            ItemStatRows.FillPossible(body, key.Value);
            AddSlot(_vaultTop, card, isNew: true, withActions: false);
        }

        // Below: a slot per copy, then the empty ones, then the locked ones (MaxCap in all)
        for (int i = 0; i < ItemDatabase.MaxCap; i++)
        {
            if (i < entry.Copies.Count) AddCopySlot(entry.Copies[i], compared, deciding, canChange);
            else if (i < entry.Cap) AddEmptySlot(deciding, canChange);
            else AddLockedSlot(entry, i);
        }
    }

    void ShowVaultMessage(string text)
    {
        _vaultMessage.text = text ?? "";
        _vaultMessage.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // A copy: its star and tags, who wears it, its stats; Swap in (while an item dropped) and trash
    void AddCopySlot(Item copy, Item compared, bool deciding, bool canChange)
    {
        var account = AccountManager.Instance;
        var card = CreateCard(null, copy, null, out _, compact: true);
        var marks = new VisualElement { pickingMode = PickingMode.Ignore };
        marks.AddToClassList("idb-marks");
        ItemMarks.AddToggles(marks, copy);
        card.Q(className: "idb-card__top").Insert(0, marks);
        var wearers = Wearers(copy.Guid).ToList();
        var worn = new Label(wearers.Count > 0 ? string.Join("\n", wearers) : "Not worn") { pickingMode = PickingMode.Ignore };
        worn.AddToClassList("idb-card__wearers");
        if (wearers.Count == 0) worn.style.color = (Color)new Color32(138, 143, 153, 255);
        card.Insert(1, worn);
        card.EnableInClassList(ComparedClass, copy == compared);
        if (deciding) UiNav.Hover(card, () => CompareWith(copy), () => { });
        _slotCards.Add((card, copy));

        var actions = AddSlot(_vaultSlots, card);
        if (deciding)
        {
            string cantSwap = !canChange ? "Only in town or at difficulty 1" : copy.Favorite ? "Favorites can't be swapped out" : null;
            AddTextAction(actions, "Swap in", true, cantSwap == null, cantSwap ?? "The dropped item takes this slot; this one is trashed for a token",
                          () => account.ReplaceWithDrop(copy.Guid));
        }
        string cantTrash = !canChange ? "Only in town or at difficulty 1" : account != null ? account.CantSalvage(copy) : "No account";
        AddTrashAction(actions, cantTrash, () => account.Salvage(copy.Guid), "Trash this one for a token");
    }

    void AddEmptySlot(bool deciding, bool canChange)
    {
        var card = new VisualElement();
        card.AddToClassList("idb-card");
        card.AddToClassList("idb-card--empty");
        var text = new Label("Empty slot") { pickingMode = PickingMode.Ignore };
        text.AddToClassList("idb-card__empty-text");
        card.Add(text);
        var actions = AddSlot(_vaultSlots, card);
        if (deciding)
            AddTextAction(actions, "Place here", true, canChange, canChange ? "Keep the dropped item in this slot" : "Only in town or at difficulty 1",
                          () => AccountManager.Instance.KeepDrop());
        else actions.AddToClassList("idb-slot__actions--idle");
    }

    // A slot not bought yet: only the next one can be, for gold
    void AddLockedSlot(ItemDatabase.Entry entry, int index)
    {
        var card = new VisualElement();
        card.AddToClassList("idb-card");
        card.AddToClassList("idb-card--locked");
        card.Add(ItemMarks.Lock(LockColor));
        var text = new Label("Locked slot") { pickingMode = PickingMode.Ignore };
        text.AddToClassList("idb-card__empty-text");
        card.Add(text);
        var actions = AddSlot(_vaultSlots, card);

        var account = AccountManager.Instance;
        long price = 500L << (index - ItemDatabase.StartingCap);
        bool next = index == entry.Cap;
        bool affordable = account != null && account.Gold >= price;
        string why = !next ? "Unlock the slots before it first" : !affordable ? $"Needs {price:N0} gold" : "Unlock this slot";
        var key = entry.Key;
        // "Unlock 500": the text and the price as two labels (a label's children draw over its own text)
        var button = new VisualElement();
        button.AddToClassList("idb-action");
        var unlock = new Label("Unlock") { pickingMode = PickingMode.Ignore };
        unlock.AddToClassList("idb-action__text");
        button.Add(unlock);
        var gold = new Label($"{price:N0} gold") { pickingMode = PickingMode.Ignore };
        gold.AddToClassList("idb-action__gold");
        button.Add(gold);
        AddAction(actions, button, next && affordable, why, () => account.UnlockSlot(key));
    }

    // A card: an optional label row, the item's name, rarity and stats (compared with compareTo)
    static VisualElement CreateCard(string label, Item item, Item compareTo, out VisualElement body, bool compact = false)
    {
        var card = new VisualElement();
        card.AddToClassList("idb-card");
        if (item != null)
        {
            var color = ItemText.TitleColor(item);
            card.style.borderTopColor = color;
            card.style.borderBottomColor = color;
            card.style.borderLeftColor = color;
            card.style.borderRightColor = color;
        }

        var top = new VisualElement { pickingMode = PickingMode.Ignore };
        top.AddToClassList("idb-card__top");
        if (label != null)
        {
            var labelElement = new Label(label) { pickingMode = PickingMode.Ignore };
            labelElement.AddToClassList("idb-card__label");
            top.Add(labelElement);
        }
        card.Add(top);

        // Every slot holds the same kind and rarity, so only the dropped item's card names it
        if (label != null)
        {
            var title = new Label(item != null ? item.BaseItem.Name : "") { pickingMode = PickingMode.Ignore };
            title.AddToClassList("idb-card__title");
            if (item != null) title.style.color = ItemText.TitleColor(item);
            card.Add(title);
            var subtitle = new Label(item != null ? ItemText.Subtitle(item) : "") { pickingMode = PickingMode.Ignore };
            subtitle.AddToClassList("idb-card__subtitle");
            card.Add(subtitle);
        }

        body = new VisualElement { pickingMode = PickingMode.Ignore };
        body.AddToClassList("idb-card__body");
        if (item != null) ItemStatRows.Fill(body, item, compareTo, compact);
        card.Add(body);
        return card;
    }

    // The card with its button bar joined under it; returns the bar
    static VisualElement AddSlot(VisualElement row, VisualElement card, bool isNew = false, bool withActions = true)
    {
        var slot = new VisualElement();
        slot.AddToClassList("idb-slot");
        slot.EnableInClassList("idb-slot--new", isNew);
        slot.Add(card);
        var actions = new VisualElement();
        actions.AddToClassList("idb-slot__actions");
        if (withActions) slot.Add(actions);
        else card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 6;
        row.Add(slot);
        return actions;
    }

    Label AddTextAction(VisualElement actions, string text, bool main, bool enabled, string tooltip, Func<bool> onClick)
    {
        var button = new Label(text);
        button.AddToClassList("idb-action");
        button.EnableInClassList("idb-action--main", main);
        AddAction(actions, button, enabled, tooltip, onClick);
        return button;
    }

    void AddTrashAction(VisualElement actions, string cant, Func<bool> onClick, string tooltip)
    {
        var button = new VisualElement();
        button.AddToClassList("idb-action");
        button.AddToClassList("idb-action--icon");
        button.EnableInClassList("idb-action--wide", actions.childCount == 0);
        button.Add(ItemMarks.Trash(IconColor));
        AddAction(actions, button, cant == null, cant ?? tooltip, onClick);
    }

    // Greyed (with why in its tooltip) when it can't be used now
    void AddAction(VisualElement actions, VisualElement button, bool enabled, string tooltip, Func<bool> onClick)
    {
        button.EnableInClassList(ActionOffClass, !enabled);
        button.tooltip = tooltip;
        Action click = () =>
        {
            var key = VaultKey;
            if (!enabled || onClick == null || !onClick()) return;
            // Done with a drop: on to the next one while more wait, else stay on this kind and rarity
            var account = _subscribedAccount;
            _vaultKey = account != null && account.NextDrop != null ? null : key;
            _compareGuid = null;
            _dirty = true;
        };
        button.RegisterCallback<ClickEvent>(_ => click());
        UiNav.Clickable(button, click);
        actions.Add(button);
    }

    // Hovering a slot compares the dropped item with its copy
    void CompareWith(Item copy)
    {
        var drop = _subscribedAccount != null ? _subscribedAccount.NextDrop : null;
        if (_dropBody == null || drop == null || copy.Guid == _compareGuid) return;
        _compareGuid = copy.Guid;
        ItemStatRows.Fill(_dropBody, drop.Item, copy, compact: true);
        foreach (var (card, slotCopy) in _slotCards) card.EnableInClassList(ComparedClass, slotCopy == copy);
    }

    // Dev: a new roll of the vault's kind and rarity next to the player who has the panel
    void DropInVault() => DevDrop(VaultKey);

    // Dev: the collection's shown tile (found or not)
    void DropShown() => DevDrop(_shown?.Entry.Key);

    // Dev account only: drops a new roll of this kind and rarity near the player
    void DevDrop(ItemKey? key)
    {
        var loot = LootGenerationManager.Instance;
        var groundLoot = GroundLootManager.Instance;
        if (key == null || loot == null || groundLoot == null || !AccountManager.DevTools) return;
        groundLoot.DropNearPlayer(loot.RollItem(key.Value.BaseItem, key.Value.Rarity), _owner);
    }

    // The account's characters wearing this copy, with the slot: "Ayla (Ring 2)"
    static IEnumerable<string> Wearers(string guid)
    {
        var account = AccountManager.Instance;
        if (account == null || string.IsNullOrEmpty(guid)) yield break;
        foreach (var character in account.Characters)
            foreach (var equipped in character.Equipped)
                if (equipped.ItemGuid == guid) yield return $"{character.Name} ({SlotName(equipped.Slot)})";
    }

    // "Ring1Slot" -> "Ring 1"
    static string SlotName(string slotName)
    {
        var name = slotName.EndsWith("Slot") ? slotName.Substring(0, slotName.Length - 4) : slotName;
        return name.Length > 0 && char.IsDigit(name[name.Length - 1]) ? $"{name.Substring(0, name.Length - 1)} {name[name.Length - 1]}" : name;
    }
}
