using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Equipment;
using Loottables;
using UnityEngine;

/// <summary>
/// Account-wide state that outlives scenes: who is playing (the platform's account, e.g. Steam, when the platform has
/// one; otherwise the name given in the main menu, used as the ID for saved data), the account's characters and which one is played, the item database
/// shared by all characters, and the queue of dropped items waiting for the player (reviewed in ItemDatabasePanelHUD). Play mode only for now.
/// </summary>
public class AccountManager : MonoBehaviour
{
    public enum DropKind
    {
        NewItem,    // The entry was empty: the item is already stored, the review just shows it
        Compare,    // The entry has copies: the player keeps it (room permitting), salvages it or replaces a copy with it
    }

    public class PendingDrop
    {
        public Item Item;
        public DropKind Kind;
        public ItemKey Key => ItemKey.Of(Item);
    }

    public static AccountManager Instance;

    // ---------- Account ----------

    /// <summary>The account used when a game scene is played without going through the main menu.</summary>
    public const string DefaultAccountName = "Dev";
    public const int MaxNameLength = 20;
    const string LastNameKey = "PerfectLoot.LastAccountName";

    string _accountName = DefaultAccountName;
    string _accountId = ToAccountId(DefaultAccountName);

    /// <summary>The name shown: the platform's name for the player (e.g. Steam), or the name as the player typed it.</summary>
    public string AccountName => _accountName;

    /// <summary>
    /// The ID for saved data: the platform and its player ID (e.g. "steam_7656..."), so renaming the profile keeps the
    /// saves; or the typed name in lowercase, so "Matt" and "matt" are the same account.
    /// </summary>
    public string AccountId => _accountId;

    /// <summary>Signed in through the platform (Steam): the name can't be changed in the main menu.</summary>
    public bool IsPlatformAccount { get; private set; }

    /// <summary>Developer tools such as the Item Database's Drop button: in the editor and Development Builds only.</summary>
    public static bool DevTools => Debug.isDebugBuild;

    /// <summary>The name last signed in with (on this machine), or empty.</summary>
    public static string LastAccountName => CleanName(PlayerPrefs.GetString(LastNameKey, ""));

    public static bool IsValidNameCharacter(char c) =>
        (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_';

    /// <summary>The name without the characters a name can't have, at most MaxNameLength long.</summary>
    public static string CleanName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        var clean = new StringBuilder(name.Length);
        foreach (char c in name)
            if (IsValidNameCharacter(c) && clean.Length < MaxNameLength) clean.Append(c);
        return clean.ToString();
    }

    public static bool IsValidName(string name) => !string.IsNullOrEmpty(name) && CleanName(name) == name;

    public static string ToAccountId(string name) => name.ToLowerInvariant();

    /// <summary>Raised after SignIn changed the account.</summary>
    public event Action AccountChanged;

    /// <summary>
    /// Plays as this account from now on and remembers the name for the next launch. A new account gets an empty item
    /// database saved. The database is loaded for the account the next time it's used. False if the name isn't valid.
    /// </summary>
    public bool SignIn(string name)
    {
        if (!IsValidName(name)) return false;
        PlayerPrefs.SetString(LastNameKey, name);
        PlayerPrefs.Save();
        Use(name, ToAccountId(name), false);
        return true;
    }

    /// <summary>
    /// Plays as the platform's account (Steam) when the platform has one; false otherwise (no Steam: the main menu asks
    /// for a name). The first time, an account with no saves gets a copy of the Dev account's.
    /// </summary>
    public bool SignInWithPlatform()
    {
        var platform = Platform.Current;
        if (platform.PlayerId == 0) return false;
        string id = $"{platform.Name.ToLowerInvariant()}_{platform.PlayerId}";
        string dev = ToAccountId(DefaultAccountName);
        if (!AccountSaves.HasAccount(id) && AccountSaves.CopyAccount(dev, id))
            Debug.Log($"AccountManager: copied the {DefaultAccountName} account's saves to the {platform.Name} account {id}.");
        string name = platform.PlayerName;
        Use(string.IsNullOrEmpty(name) ? platform.Name : name, id, true);
        return true;
    }

    void Use(string name, string id, bool platform)
    {
        _accountName = name;
        _accountId = id;
        IsPlatformAccount = platform;

        if (!AccountSaves.HasItemDatabase(AccountId)) AccountSaves.WriteItemDatabase(AccountId, null);
        _itemsInitialized = false;
        _pendingDrops.Clear();
        NewItems.Clear();
        _charactersLoaded = false;
        _characters.Clear();
        _statistics = null;
        _goldLoaded = false;
        System.Array.Clear(_selected, 0, _selected.Length);
        AccountChanged?.Invoke();
        GoldChanged?.Invoke();
        PendingDropsChanged?.Invoke();
        CharactersChanged?.Invoke();
    }

    // ---------- Characters ----------

    readonly List<AccountCharacter> _characters = new List<AccountCharacter>();
    bool _charactersLoaded;
    string _lastPlayedGuid;

    /// <summary>The account's characters, oldest first. Loaded from the account's save on first use.</summary>
    public IReadOnlyList<AccountCharacter> Characters
    {
        get
        {
            EnsureCharactersLoaded();
            return _characters;
        }
    }

    readonly AccountCharacter[] _selected = new AccountCharacter[GameInput.MaxPlayers];

    /// <summary>The character player 1 plays in the game scene, or null (e.g. a game scene played without the main menu).</summary>
    public AccountCharacter SelectedCharacter => _selected[0];

    /// <summary>The character a local player plays (0 is player 1), or null.</summary>
    public AccountCharacter SelectedCharacterOf(int playerIndex) =>
        playerIndex >= 0 && playerIndex < _selected.Length ? _selected[playerIndex] : null;

    /// <summary>The character the account last went on an adventure with, or null.</summary>
    public AccountCharacter LastPlayedCharacter => Characters != null ? FindCharacter(_lastPlayedGuid) : null;  // Characters loads _lastPlayedGuid first

    /// <summary>Raised after a character was created or deleted, or the account changed.</summary>
    public event Action CharactersChanged;

    public AccountCharacter FindCharacter(string guid)
    {
        if (string.IsNullOrEmpty(guid)) return null;
        foreach (var character in Characters)
            if (character.Guid == guid) return character;
        return null;
    }

    /// <summary>Whether a character on the account already has this name, ignoring case.</summary>
    public bool IsCharacterNameTaken(string name)
    {
        foreach (var character in Characters)
            if (string.Equals(character.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>
    /// Adds a level 1 character to the account with its class's starting items equipped, and saves it. Null when the
    /// name isn't valid (same rules as account names) or taken, or the class or resource is None.
    /// </summary>
    public AccountCharacter CreateCharacter(string name, ClassType classType, ResourceType resource,
                                            IReadOnlyList<RollableItem> startingItems = null)
    {
        if (!IsValidName(name) || IsCharacterNameTaken(name) || classType == ClassType.None || resource == ResourceType.None) return null;
        var character = new AccountCharacter
        {
            Guid = Guid.NewGuid().ToString("N"),
            Name = name,
            Class = classType,
            Resource = resource,
            Level = 1,
            NewToTown = true,
        };
        GiveStartingItems(character, startingItems);
        _characters.Add(character);
        SaveCharacters();
        CharactersChanged?.Invoke();
        return character;
    }

    /// <summary>Replaces what the character has equipped and saves (InventoryManager, after a slot changed).</summary>
    public void SetEquipped(AccountCharacter character, IEnumerable<AccountCharacter.EquippedItem> equipped)
    {
        if (character == null || !_characters.Contains(character)) return;
        character.Equipped = new List<AccountCharacter.EquippedItem>(equipped);
        SaveCharacters();
    }

    /// <summary>
    /// Replaces the character's equipped active skills or passives (SkillType / PassiveType names by slot, "" for empty)
    /// and saves (ActiveSkillManager, PassiveSkillManager). Null leaves that list as it is.
    /// </summary>
    public void SetSkills(AccountCharacter character, IEnumerable<string> activeSkills, IEnumerable<string> passives)
    {
        if (character == null || !_characters.Contains(character)) return;
        if (activeSkills != null) character.ActiveSkills = new List<string>(activeSkills);
        if (passives != null) character.Passives = new List<string>(passives);
        SaveCharacters();
    }

    /// <summary>Saves the character's GotSecondSkill and SeenSkills after ActiveSkillManager changed them.</summary>
    public void SaveSkillProgress(AccountCharacter character)
    {
        if (character == null || !_characters.Contains(character)) return;
        SaveCharacters();
    }

    /// <summary>The character is in a town for the first time: from now on the game starts it there. Saves.</summary>
    public void MarkVisitedTown(AccountCharacter character)
    {
        if (character == null || !character.NewToTown || !_characters.Contains(character)) return;
        character.NewToTown = false;
        SaveCharacters();
    }

    /// <summary>True when any of the account's characters has finished this dungeon.</summary>
    public bool AnyCharacterFinished(string dungeonId) =>
        Characters != null && Characters.Any(c => c.CompletedDungeons.Any(d => d.DungeonId == dungeonId && d.Count > 0));

    /// <summary>A dungeon run started at this difficulty: the character remembers it for next time, and saves (DungeonManager).</summary>
    public void RecordDungeonStarted(AccountCharacter character, string dungeonId, int difficulty)
    {
        var record = DungeonRecord(character, dungeonId);
        if (record == null || record.Last == difficulty) return;
        record.Last = Mathf.Max(1, difficulty);
        SaveCharacters();
    }

    /// <summary>Counts a finished dungeon on the character, unlocks the next difficulty, and saves (DungeonManager).</summary>
    public void RecordDungeonCompleted(AccountCharacter character, string dungeonId, int difficulty)
    {
        var record = DungeonRecord(character, dungeonId);
        if (record == null) return;
        record.Count++;
        record.Last = Mathf.Max(1, difficulty);
        record.Highest = Mathf.Max(record.Highest, record.Last);
        SaveCharacters();
    }

    // The character's record of the dungeon, made when missing; null for no character or dungeon
    AccountCharacter.CompletedDungeon DungeonRecord(AccountCharacter character, string dungeonId)
    {
        if (character == null || !_characters.Contains(character) || string.IsNullOrEmpty(dungeonId)) return null;
        var record = character.CompletedDungeons.Find(entry => entry.DungeonId == dungeonId);
        if (record == null) character.CompletedDungeons.Add(record = new AccountCharacter.CompletedDungeon { DungeonId = dungeonId });
        return record;
    }

    /// <summary>Sets the character's level and experience (CharacterManager). Saves now when save is true, otherwise with the next save.</summary>
    public void SetProgress(AccountCharacter character, int level, int experience, bool save)
    {
        if (character == null || !_characters.Contains(character)) return;
        character.Level = level;
        character.Experience = experience;
        if (save) SaveCharacters();
    }

    // Equips a Normal item of each kind: the account's own if it has found one, otherwise a new one rolled into the
    // database. Each goes into the first free slot of its type.
    void GiveStartingItems(AccountCharacter character, IReadOnlyList<RollableItem> startingItems)
    {
        if (startingItems == null || startingItems.Count == 0) return;
        var loot = LootGenerationManager.Instance;
        if (loot == null)
        {
            Debug.LogWarning($"AccountManager: no LootGenerationManager, so {character.Name} gets no starting items. " +
                             "Run Tools → Create Main Menu Scene to add one to the menu.", this);
            return;
        }

        foreach (var baseItem in startingItems)
        {
            if (baseItem == null) continue;
            if (string.IsNullOrEmpty(baseItem.Id))
            {
                Debug.LogWarning($"AccountManager: starting item {baseItem.name} has no Id. Run Tools → Assign Item IDs.", this);
                continue;
            }
            var key = new ItemKey(baseItem, Rarity.Normal);
            if (!Items.Contains(key))
            {
                Debug.LogWarning($"AccountManager: starting item {key} isn't in the item database (not in a loot table, or can't be Normal).", this);
                continue;
            }
            if (character.Equipped.Any(equipped => equipped.BaseItemId == baseItem.Id && equipped.Rarity == Rarity.Normal)) continue;
            // The account's first copy, found or rolled now
            if (Items.CopiesOf(key).Count == 0 && !Items.Add(loot.RollItem(baseItem, Rarity.Normal))) continue;
            var copy = Items.CopiesOf(key)[0];

            string slot = InventoryManager.SlotNamesFor(baseItem.ItemType).FirstOrDefault(name => character.Equipped.All(equipped => equipped.Slot != name));
            if (slot == null)
            {
                Debug.LogWarning($"AccountManager: no free {baseItem.ItemType} slot for {character.Name}'s starting item {key}.", this);
                continue;
            }
            character.Equipped.Add(new AccountCharacter.EquippedItem { Slot = slot, ItemGuid = copy.Guid, BaseItemId = baseItem.Id, Rarity = Rarity.Normal });
        }
    }

    /// <summary>Removes the character from the account and saves. False if the account has no such character.</summary>
    public bool DeleteCharacter(string guid)
    {
        var character = FindCharacter(guid);
        if (character == null) return false;
        _characters.Remove(character);
        Statistics.RemoveCharacter(guid);
        SaveStatistics();
        if (_lastPlayedGuid == guid) _lastPlayedGuid = null;
        for (int i = 0; i < _selected.Length; i++)
            if (_selected[i] == character) _selected[i] = null;
        SaveCharacters();
        CharactersChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Plays this character in the next game scene (player 1's remembered as last played). False if there's no such
    /// character, or the other player has it.
    /// </summary>
    public bool SelectCharacter(string guid, int playerIndex = 0)
    {
        var character = FindCharacter(guid);
        if (character == null || playerIndex < 0 || playerIndex >= _selected.Length) return false;
        for (int i = 0; i < _selected.Length; i++)
            if (i != playerIndex && _selected[i] == character) return false;
        _selected[playerIndex] = character;
        if (playerIndex > 0) return true;
        _lastPlayedGuid = guid;
        SaveCharacters();
        return true;
    }

    /// <summary>A local player stops playing a character (player 2 leaving).</summary>
    public void ClearSelection(int playerIndex)
    {
        if (playerIndex >= 0 && playerIndex < _selected.Length) _selected[playerIndex] = null;
    }

    void EnsureCharactersLoaded()
    {
        if (_charactersLoaded) return;
        _charactersLoaded = true;
        // An unreadable save leaves the account without characters; it was copied aside before the next save replaces it
        AccountSaves.ReadCharacters(AccountId, _characters, out _lastPlayedGuid);
        if (_itemsInitialized) FillEquippedCopies();
    }

    // Saves from before copies say what a character wears by kind and rarity only: that's the entry's first copy
    void FillEquippedCopies()
    {
        bool changed = false;
        foreach (var character in _characters)
            foreach (var equipped in character.Equipped)
            {
                if (equipped.ItemGuid != null && _items.Find(equipped.ItemGuid) != null) continue;
                var kind = FindBaseItem(equipped.BaseItemId);
                var copies = kind != null ? _items.CopiesOf(new ItemKey(kind, equipped.Rarity)) : null;
                if (copies == null || copies.Count == 0 || equipped.ItemGuid == copies[0].Guid) continue;
                equipped.ItemGuid = copies[0].Guid;
                changed = true;
            }
        if (changed) SaveCharacters();
    }

    void SaveCharacters() => AccountSaves.WriteCharacters(AccountId, _characters, _lastPlayedGuid);

    // ---------- Statistics ----------

    AccountStatistics _statistics;

    /// <summary>The account's statistics and its characters' (StatisticsRecorder counts them). Loaded on first use.</summary>
    public AccountStatistics Statistics
    {
        get
        {
            if (_statistics == null)
            {
                _statistics = new AccountStatistics();
                AccountSaves.ReadStatistics(AccountId, _statistics);
            }
            return _statistics;
        }
    }

    /// <summary>Writes the statistics, if they were loaded.</summary>
    public void SaveStatistics()
    {
        if (_statistics != null) AccountSaves.WriteStatistics(AccountId, _statistics);
    }

    // ---------- Gold ----------

    long _gold;
    bool _goldLoaded;

    /// <summary>The account's gold, shared by all its characters. Loaded from its save on first use.</summary>
    public long Gold
    {
        get
        {
            LoadWallet();
            return _gold;
        }
    }

    void LoadWallet()
    {
        if (_goldLoaded) return;
        _goldLoaded = true;
        _gold = AccountSaves.ReadWallet(AccountId);
    }

    /// <summary>Raised after the gold changed, or the account did.</summary>
    public event Action GoldChanged;

    /// <summary>Adds gold to the account and saves it. Nothing for 0 or less.</summary>
    public void AddGold(long amount)
    {
        if (amount <= 0) return;
        LoadWallet();
        _gold += amount;
        SaveWallet();
    }

    void SaveWallet()
    {
        AccountSaves.WriteWallet(AccountId, _gold);
        GoldChanged?.Invoke();
    }

    [SerializeField, Tooltip("Read-only: one entry per item kind and rarity, with the copies found")]
    ItemDatabase _items = new ItemDatabase();
    bool _itemsInitialized;
    bool _loadingItems;     // Storing saved items doesn't save them again

    // RollableItem.Id -> item kind, for every kind in the database
    readonly Dictionary<string, RollableItem> _itemsById = new Dictionary<string, RollableItem>();

    // Item kind -> names of the loot tables that contain it
    readonly Dictionary<RollableItem, List<string>> _sources = new Dictionary<RollableItem, List<string>>();

    readonly List<PendingDrop> _pendingDrops = new List<PendingDrop>();

    /// <summary>Dropped items waiting for the player, oldest first.</summary>
    public IReadOnlyList<PendingDrop> PendingDrops => _pendingDrops;

    /// <summary>Raised after a drop was queued or resolved.</summary>
    public event Action PendingDropsChanged;

    /// <summary>
    /// The account's item database. Built on first use from every item in LootGenerationManager's loot tables (items
    /// that can't drop get no entries), so it's ready no matter which manager's Start runs first, and then filled from
    /// the account's save. Saved again after every change.
    /// </summary>
    public ItemDatabase Items
    {
        get
        {
            if (!_itemsInitialized) InitializeItems();
            return _items;
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);     // Only roots can be kept (usually GameBootstrap's Services)
        _items.ItemChanged += OnItemChanged;
        _items.ItemReplaced += OnItemReplaced;
        SignInWithPlatform();     // Without Steam: the Dev account until the main menu signs in with a name
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void InitializeItems()
    {
        var loot = LootGenerationManager.Instance;
        if (loot == null)
        {
            Debug.LogWarning("AccountManager: no LootGenerationManager yet, so the item database has no entries.", this);
            return;
        }

        _sources.Clear();
        var visited = new HashSet<LootTable>();
        foreach (var table in loot.AllLootTables)
            CollectItems(table, visited);

        _items.Initialize(_sources.Keys);
        LoadItems(loot.GenerationSettings);
        _itemsInitialized = true;
        if (_charactersLoaded) FillEquippedCopies();
    }

    // Fills the freshly built database from the account's save (a new account gets its empty database saved)
    void LoadItems(GenerationSettings settings)
    {
        var itemsById = _itemsById;
        itemsById.Clear();
        int missingIds = 0;
        foreach (var item in _sources.Keys)
        {
            if (string.IsNullOrEmpty(item.Id)) { missingIds++; continue; }
            if (!itemsById.TryAdd(item.Id, item))
                Debug.LogWarning($"AccountManager: {item.name} and {itemsById[item.Id].name} have the same Id. Run Tools → Assign Item IDs.", this);
        }
        if (missingIds > 0)
            Debug.LogWarning($"AccountManager: {missingIds} items have no Id, so they can't be loaded or saved. Run Tools → Assign Item IDs.", this);

        if (!AccountSaves.HasItemDatabase(AccountId))
        {
            AccountSaves.WriteItemDatabase(AccountId, _items);
            return;
        }
        _loadingItems = true;
        try
        {
            int loaded = AccountSaves.ReadItemDatabase(AccountId, _items, itemsById, settings);
            if (loaded >= 0) Debug.Log($"AccountManager: loaded {loaded} items for account '{AccountName}'.", this);
        }
        finally
        {
            _loadingItems = false;
        }
    }

    void OnItemChanged(ItemKey key)
    {
        if (!_loadingItems && _itemsInitialized) AccountSaves.WriteItemDatabase(AccountId, _items);
    }

    // Every character that wore the replaced copy wears the new one (the loaded ones' InventoryManagers move theirs too)
    void OnItemReplaced(string oldGuid, string newGuid)
    {
        bool changed = false;
        foreach (var character in Characters ?? Array.Empty<AccountCharacter>())
            foreach (var equipped in character.Equipped)
                if (equipped.ItemGuid == oldGuid)
                {
                    equipped.ItemGuid = newGuid;
                    changed = true;
                }
        if (changed) SaveCharacters();
    }

    /// <summary>True when any of the account's characters (or a local player's slots) has this copy equipped.</summary>
    public bool IsWorn(string guid)
    {
        if (string.IsNullOrEmpty(guid)) return false;
        foreach (var character in Characters ?? Array.Empty<AccountCharacter>())
            if (character.Equipped.Any(equipped => equipped.ItemGuid == guid)) return true;
        for (int i = 0; i < GameInput.MaxPlayers; i++)
        {
            var inventory = InventoryManager.For(i);
            if (inventory != null && inventory.SlotWith(guid) != null) return true;
        }
        return false;
    }

    /// <summary>Why this copy can't be salvaged (favorite, worn), or null when it can.</summary>
    public string CantSalvage(Item item)
    {
        if (item == null) return "No item";
        if (item.Favorite) return "Favorites can't be salvaged";
        if (IsWorn(item.Guid)) return "Worn by a character";
        return null;
    }

    /// <summary>Removes the copy from the item database for a token of its kind and rarity. False when CantSalvage says why not.</summary>
    public bool Salvage(string guid)
    {
        var item = Items.Find(guid);
        if (CantSalvage(item) != null || !Items.Remove(guid)) return false;
        Items.AddToken(ItemKey.Of(item));
        return true;
    }

    /// <summary>Gold for the entry's next slot (500, 1,000, 2,000: placeholders), or 0 when it has all of them.</summary>
    public static long UnlockPrice(ItemDatabase.Entry entry) =>
        entry == null || !entry.CanUnlock ? 0 : 500L << (entry.Cap - ItemDatabase.StartingCap);

    /// <summary>Buys the entry's next slot with gold. False when it has every slot or the gold isn't there.</summary>
    public bool UnlockSlot(ItemKey key)
    {
        var entry = Items.EntryOf(key);
        long price = UnlockPrice(entry);
        if (price <= 0 || Gold < price) return false;
        _gold -= price;
        SaveWallet();
        Items.SetCap(key, entry.Cap + 1);
        return true;
    }

    // Walks nested loot tables; each table once, so cycles can't loop forever
    void CollectItems(LootTable table, HashSet<LootTable> visited)
    {
        if (table == null || !visited.Add(table) || table.Entries == null) return;
        string tableName = string.IsNullOrWhiteSpace(table.Name) ? table.name : table.Name;
        foreach (var entry in table.Entries)
        {
            if (entry?.Entry is RollableItem item)
            {
                if (!_sources.TryGetValue(item, out var names)) _sources[item] = names = new List<string>();
                if (!names.Contains(tableName)) names.Add(tableName);
            }
            else if (entry?.Entry is LootTable nested) CollectItems(nested, visited);
        }
    }

    /// <summary>The database's item kind with this RollableItem.Id, or null.</summary>
    public RollableItem FindBaseItem(string id)
    {
        if (!_itemsInitialized) InitializeItems();
        return !string.IsNullOrEmpty(id) && _itemsById.TryGetValue(id, out var item) ? item : null;
    }

    /// <summary>Where this item kind can drop: the names of the loot tables that contain it. Later also enemies.</summary>
    public IReadOnlyList<string> SourcesOf(RollableItem item)
    {
        if (!_itemsInitialized) InitializeItems();
        return item != null && _sources.TryGetValue(item, out var names) ? names : Array.Empty<string>();
    }

    // ---------- Drops ----------

    /// <summary>
    /// A rolled item dropped. If its entry is empty it's stored right away (the review just shows it); otherwise it waits
    /// in PendingDrops until the player keeps it, salvages it or replaces a copy with it (KeepDrop, SalvageDrop,
    /// ReplaceWithDrop).
    /// </summary>
    public void ReceiveDrop(Item item)
    {
        if (item == null || item.BaseItem == null) return;
        var key = ItemKey.Of(item);
        if (!Items.Contains(key))
        {
            Debug.LogWarning($"AccountManager: dropped {key} has no database entry, ignoring it.", this);
            return;
        }

        var kind = Items.CopiesOf(key).Count == 0 ? DropKind.NewItem : DropKind.Compare;
        if (kind == DropKind.NewItem)
        {
            Items.Add(item);
            NewItems.Found(key);
        }
        _pendingDrops.Add(new PendingDrop { Item = item, Kind = kind });
        PendingDropsChanged?.Invoke();
    }

    /// <summary>The oldest pending drop, or null.</summary>
    public PendingDrop NextDrop => _pendingDrops.Count > 0 ? _pendingDrops[0] : null;

    /// <summary>Oldest pending drop: a new item is just acknowledged; another copy is added if its entry has room.</summary>
    public bool KeepDrop()
    {
        var drop = NextDrop;
        if (drop == null) return false;
        if (drop.Kind == DropKind.Compare && !Items.Add(drop.Item)) return false;
        if (drop.Kind == DropKind.Compare) NewItems.Found(drop.Key);
        return FinishDrop();
    }

    /// <summary>Oldest pending drop: salvaged right away for a token of its kind and rarity (Compare drops only; new items are already kept).</summary>
    public bool SalvageDrop()
    {
        var drop = NextDrop;
        if (drop == null || drop.Kind != DropKind.Compare) return false;
        Items.AddToken(drop.Key);
        return FinishDrop();
    }

    /// <summary>
    /// Oldest pending drop: takes the place of the copy with oldGuid, which is salvaged for a token (not a favorite).
    /// Whoever wore that copy wears the new item.
    /// </summary>
    public bool ReplaceWithDrop(string oldGuid)
    {
        var drop = NextDrop;
        var old = Items.Find(oldGuid);
        if (drop == null || drop.Kind != DropKind.Compare || old == null || old.Favorite) return false;
        if (!Items.Replace(oldGuid, drop.Item)) return false;
        NewItems.Found(drop.Key);
        Items.AddToken(drop.Key);
        return FinishDrop();
    }

    bool FinishDrop()
    {
        _pendingDrops.RemoveAt(0);
        PendingDropsChanged?.Invoke();
        return true;
    }
}
