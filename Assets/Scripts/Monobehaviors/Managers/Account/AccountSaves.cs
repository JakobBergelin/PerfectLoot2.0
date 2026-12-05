using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Equipment;
using UnityEngine;

/// <summary>
/// Reads and writes account save data: one folder per account under persistentDataPath/Accounts, named by the account
/// ID. JSON, so it can be read while debugging. Only found items are written. An item is its base item (by Id), seed and
/// roll version: loading rolls it again from those, so balance changes reach saved items and edited values do nothing.
/// The saved rarity and affixes are only there to read; an item whose saved rarity isn't what its seed rolls, that fails
/// ItemValidation, or that shares its Guid is loaded marked Unverified. The account's characters are saved next to it.
/// </summary>
public static class AccountSaves
{
    const string ItemDatabaseFile = "ItemDatabase.json";
    // 2: items are rolled from their seed. Older saves had no seeds; during development their items are dropped.
    // 3: several copies per kind and rarity, with caps, favorites and tags. Version 2 saves load as one copy each.
    const int ItemDatabaseVersion = 3;
    const int OldestReadableItemDatabase = 2;
    const string CharactersFile = "Characters.json";
    const int CharactersVersion = 1;
    const string StatisticsFile = "Statistics.json";
    const int StatisticsVersion = 1;
    const string LeaderboardsFile = "Leaderboards.json";
    const int LeaderboardsVersion = 1;
    const string WalletFile = "Wallet.json";
    const int WalletVersion = 1;

    [Serializable]
    class WalletData
    {
        public int Version;
        public long Gold;
    }

    static string WalletPath(string accountId) => Path.Combine(FolderOf(accountId), WalletFile);

    /// <summary>Writes the account's gold (shared by all its characters).</summary>
    public static void WriteWallet(string accountId, long gold) =>
        Write(WalletPath(accountId), JsonUtility.ToJson(new WalletData { Version = WalletVersion, Gold = gold }, true));

    /// <summary>The account's gold: 0 when it has none saved, or it can't be read (then it's copied aside).</summary>
    public static long ReadWallet(string accountId)
    {
        string path = WalletPath(accountId);
        if (!File.Exists(path)) return 0;
        WalletData data = null;
        try
        {
            data = JsonUtility.FromJson<WalletData>(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogError($"Couldn't read {path}: {exception.Message}");
        }
        if (data == null)
        {
            CopyAside(path);
            return 0;
        }
        return Math.Max(0, data.Gold);
    }

    [Serializable]
    class LeaderboardsData
    {
        public int Version;
        public List<LeaderboardResult> Bests = new List<LeaderboardResult>();
    }

    static string LeaderboardsPath(string accountId) => Path.Combine(FolderOf(accountId), LeaderboardsFile);

    /// <summary>Writes the account's best dungeon finishes (LocalLeaderboard).</summary>
    public static void WriteLeaderboards(string accountId, List<LeaderboardResult> bests) =>
        Write(LeaderboardsPath(accountId), JsonUtility.ToJson(new LeaderboardsData { Version = LeaderboardsVersion, Bests = bests }, true));

    /// <summary>Fills bests from the account's save (nothing when it has none, or it can't be read: then it's copied aside).</summary>
    public static void ReadLeaderboards(string accountId, List<LeaderboardResult> bests)
    {
        bests.Clear();
        string path = LeaderboardsPath(accountId);
        if (!File.Exists(path)) return;
        LeaderboardsData data = null;
        try
        {
            data = JsonUtility.FromJson<LeaderboardsData>(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogError($"Couldn't read {path}: {exception.Message}");
        }
        if (data?.Bests == null)
        {
            CopyAside(path);
            return;
        }
        foreach (var best in data.Bests)
            if (best != null && !string.IsNullOrEmpty(best.DungeonId) && best.Players >= 1 && best.Difficulty >= 1)
            {
                best.Members ??= new List<LeaderboardMember>();
                bests.Add(best);
            }
    }

    [Serializable]
    class CharactersData
    {
        public int Version;
        public string LastPlayedGuid;
        public List<CharacterData> Characters = new List<CharacterData>();
    }

    [Serializable]
    class CharacterData
    {
        public string Guid;
        public string Name;
        public string Class;
        public string Resource;
        public int Level;
        public int Experience;
        public List<EquippedData> Equipped = new List<EquippedData>();
        public List<string> ActiveSkills = new List<string>();     // SkillType names by slot, "" for empty
        public List<string> Passives = new List<string>();         // PassiveType names by slot, "" for empty
        public bool GotSecondSkill;
        public List<string> SeenSkills = new List<string>();       // SkillType names
        public List<CompletedDungeonData> CompletedDungeons = new List<CompletedDungeonData>();
    }

    [Serializable]
    class EquippedData
    {
        public string Slot;
        public string ItemGuid;     // The copy; saves from before copies have none (their entry's first copy is used)
        public string BaseItemId;
        public string Rarity;
    }

    [Serializable]
    class CompletedDungeonData
    {
        public string DungeonId;
        public int Count;
        public int Highest;     // Saves from before difficulties have 0
        public int Last;
    }

    [Serializable]
    class ItemDatabaseData
    {
        public int Version;
        public List<ItemData> Items = new List<ItemData>();
        public List<CapData> Caps = new List<CapData>();    // Only entries with a raised cap or tokens
    }

    [Serializable]
    class CapData
    {
        public string BaseItemId;
        public string Rarity;
        public int Cap;
        public int Tokens;      // Salvage tokens of this kind and rarity
    }

    [Serializable]
    class ItemData
    {
        public string Guid;
        public string BaseItemId;
        public string BaseItemName;     // Only for reading the file
        public uint Seed;
        public int RollVersion;
        public bool Unverified;
        public bool Favorite;
        public string Tags;             // ItemTag names, e.g. "Fire, Cold"; "" or "None" for none
        // Only for reading the file (and to notice an edited rarity); loading rolls them from the seed
        public string Rarity;
        public List<AffixData> BaseAffixes = new List<AffixData>();
        public List<AffixData> RollableAffixes = new List<AffixData>();
    }

    [Serializable]
    class AffixData
    {
        public string Affix;
        public float Value;
    }

    public static string RootFolder => Path.Combine(Application.persistentDataPath, "Accounts");

    public static string FolderOf(string accountId) => Path.Combine(RootFolder, accountId);

    static string ItemDatabasePath(string accountId) => Path.Combine(FolderOf(accountId), ItemDatabaseFile);

    public static bool HasItemDatabase(string accountId) => File.Exists(ItemDatabasePath(accountId));

    /// <summary>Writes the database's copies, raised caps and tokens (none for a null database: a new account's empty database).</summary>
    public static void WriteItemDatabase(string accountId, ItemDatabase database)
    {
        var data = new ItemDatabaseData { Version = ItemDatabaseVersion };
        if (database != null)
        {
            foreach (var entry in database.Entries)
            {
                foreach (var item in entry.Copies) data.Items.Add(ToData(item));
                if ((entry.Cap > ItemDatabase.StartingCap || entry.Tokens > 0) && !string.IsNullOrEmpty(entry.Key.BaseItem.Id))
                    data.Caps.Add(new CapData { BaseItemId = entry.Key.BaseItem.Id, Rarity = entry.Key.Rarity.ToString(), Cap = entry.Cap, Tokens = entry.Tokens });
            }
        }
        Write(ItemDatabasePath(accountId), JsonUtility.ToJson(data, true));
    }

    /// <summary>
    /// Rolls the account's saved items from their seeds into the database, which must have its entries already. Items
    /// whose base item isn't in itemsById are skipped with a warning. Returns how many were stored, or -1 when the save
    /// can't be read (it's then copied aside as .unreadable, since the next save replaces it).
    /// </summary>
    public static int ReadItemDatabase(string accountId, ItemDatabase database, IReadOnlyDictionary<string, RollableItem> itemsById,
                                       GenerationSettings settings)
    {
        string path = ItemDatabasePath(accountId);
        if (settings == null)
        {
            Debug.LogError($"Can't load {path}: no GenerationSettings to roll the items with.");
            return -1;
        }
        ItemDatabaseData data = null;
        try
        {
            data = JsonUtility.FromJson<ItemDatabaseData>(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogError($"Couldn't read {path}: {exception.Message}");
        }
        if (data == null || data.Items == null)
        {
            CopyAside(path);
            return -1;
        }

        if (data.Version < OldestReadableItemDatabase)
        {
            Debug.LogWarning($"{path} is an older save format (version {data.Version}); its items are removed.");
            WriteItemDatabase(accountId, null);
            return 0;
        }

        var items = new List<Item>();
        foreach (var saved in data.Items)
        {
            var item = FromData(saved, itemsById, settings, path);
            if (item != null) items.Add(item);
        }

        // A Guid is one item: every item sharing one is suspect
        foreach (var group in items.Where(item => !string.IsNullOrEmpty(item.Guid)).GroupBy(item => item.Guid).Where(group => group.Count() > 1))
        {
            foreach (var item in group) item.Unverified = true;
            Debug.LogWarning($"{path}: {group.Count()} items share the Guid {group.Key}; they're marked Unverified.");
        }

        foreach (var cap in data.Caps ?? new List<CapData>())
        {
            if (cap != null && cap.BaseItemId != null && itemsById.TryGetValue(cap.BaseItemId, out var kind) && Enum.TryParse(cap.Rarity, out Rarity rarity))
                {

                    database.SetCap(new ItemKey(kind, rarity), cap.Cap);

                    database.SetTokens(new ItemKey(kind, rarity), cap.Tokens);

                }
        }

        // Saved copies are never lost, even past a cap
        int stored = 0;
        foreach (var item in items)
            if (database.Add(item, ignoreCap: true)) stored++;
        return stored;
    }

    static string CharactersPath(string accountId) => Path.Combine(FolderOf(accountId), CharactersFile);

    // Skills saved under an old SkillType name, by their new one
    static readonly Dictionary<string, string> RenamedSkills = new Dictionary<string, string> { { "FireHydra", "ElementalHydra" } };

    /// <summary>Writes the account's characters and which of them was played last (null for none).</summary>
    public static void WriteCharacters(string accountId, IReadOnlyList<AccountCharacter> characters, string lastPlayedGuid)
    {
        var data = new CharactersData { Version = CharactersVersion, LastPlayedGuid = lastPlayedGuid ?? "" };
        foreach (var character in characters)
        {
            var saved = new CharacterData
            {
                Guid = character.Guid,
                Name = character.Name,
                Class = character.Class.ToString(),
                Resource = character.Resource.ToString(),
                Level = character.Level,
                Experience = character.Experience,
                GotSecondSkill = character.GotSecondSkill,
            };
            saved.SeenSkills.AddRange(character.SeenSkills);
            foreach (var equipped in character.Equipped)
                saved.Equipped.Add(new EquippedData
                {
                    Slot = equipped.Slot, ItemGuid = equipped.ItemGuid ?? "", BaseItemId = equipped.BaseItemId, Rarity = equipped.Rarity.ToString(),
                });
            saved.ActiveSkills.AddRange(character.ActiveSkills);
            saved.Passives.AddRange(character.Passives);
            foreach (var completed in character.CompletedDungeons)
                saved.CompletedDungeons.Add(new CompletedDungeonData
                {
                    DungeonId = completed.DungeonId, Count = completed.Count, Highest = completed.Highest, Last = completed.Last,
                });
            data.Characters.Add(saved);
        }
        Write(CharactersPath(accountId), JsonUtility.ToJson(data, true));
    }

    /// <summary>
    /// Fills characters with the account's saved characters (none when it has no save yet). False when the save can't be
    /// read (it's then copied aside as .unreadable, since the next save replaces it).
    /// </summary>
    public static bool ReadCharacters(string accountId, List<AccountCharacter> characters, out string lastPlayedGuid)
    {
        characters.Clear();
        lastPlayedGuid = null;
        string path = CharactersPath(accountId);
        if (!File.Exists(path)) return true;

        CharactersData data = null;
        try
        {
            data = JsonUtility.FromJson<CharactersData>(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogError($"Couldn't read {path}: {exception.Message}");
        }
        if (data == null || data.Characters == null)
        {
            CopyAside(path);
            return false;
        }

        foreach (var saved in data.Characters)
        {
            if (saved == null || string.IsNullOrEmpty(saved.Guid))
            {
                Debug.LogWarning($"{path}: a character without a Guid, skipping it.");
                continue;
            }
            // A class or resource that was renamed or removed: kept, without one
            if (!Enum.TryParse(saved.Class, out ClassType classType))
                Debug.LogWarning($"{path}: {saved.Name} has an unknown class '{saved.Class}'.");
            if (!Enum.TryParse(saved.Resource, out ResourceType resourceType))
                Debug.LogWarning($"{path}: {saved.Name} has an unknown resource '{saved.Resource}'.");
            var character = new AccountCharacter
            {
                Guid = saved.Guid,
                Name = saved.Name,
                Class = classType,
                Resource = resourceType,
                Level = Mathf.Clamp(saved.Level, 1, global::Experience.MaxLevel),
                Experience = Mathf.Max(0, saved.Experience),
                GotSecondSkill = saved.GotSecondSkill,
            };
            if (saved.SeenSkills != null) character.SeenSkills.AddRange(saved.SeenSkills);
            // Saves from before equipment have none; whether the items still exist is checked when they're equipped
            foreach (var equipped in saved.Equipped ?? new List<EquippedData>())
            {
                if (equipped == null || string.IsNullOrEmpty(equipped.Slot) || string.IsNullOrEmpty(equipped.BaseItemId) ||
                    !Enum.TryParse(equipped.Rarity, out Rarity rarity))
                {
                    Debug.LogWarning($"{path}: {saved.Name} has an equipped item that can't be read, skipping it.");
                    continue;
                }
                character.Equipped.Add(new AccountCharacter.EquippedItem
                {
                    Slot = equipped.Slot, ItemGuid = string.IsNullOrEmpty(equipped.ItemGuid) ? null : equipped.ItemGuid,
                    BaseItemId = equipped.BaseItemId, Rarity = rarity,
                });
            }
            // Saves from before skills were saved have none; unknown names are skipped when they're equipped
            if (saved.ActiveSkills != null)
                foreach (var skill in saved.ActiveSkills)
                    character.ActiveSkills.Add(skill != null && RenamedSkills.TryGetValue(skill, out var renamed) ? renamed : skill);
            if (saved.Passives != null) character.Passives.AddRange(saved.Passives);
            // Saves from before dungeons have none. A dungeon finished before difficulties was finished at 1.
            foreach (var completed in saved.CompletedDungeons ?? new List<CompletedDungeonData>())
            {
                if (completed == null || string.IsNullOrEmpty(completed.DungeonId) || (completed.Count <= 0 && completed.Last <= 0)) continue;
                int count = Mathf.Max(0, completed.Count);
                character.CompletedDungeons.Add(new AccountCharacter.CompletedDungeon
                {
                    DungeonId = completed.DungeonId,
                    Count = count,
                    Highest = count > 0 ? Mathf.Max(1, completed.Highest) : Mathf.Max(0, completed.Highest),
                    Last = Mathf.Max(1, completed.Last),
                });
            }
            characters.Add(character);
        }
        lastPlayedGuid = string.IsNullOrEmpty(data.LastPlayedGuid) ? null : data.LastPlayedGuid;
        return true;
    }

    /// <summary>Whether anything is saved for the account.</summary>
    public static bool HasAccount(string accountId) => Directory.Exists(FolderOf(accountId));

    /// <summary>Copies everything saved for one account to another that has nothing saved. False if there was nothing to copy.</summary>
    public static bool CopyAccount(string fromId, string toId)
    {
        string from = FolderOf(fromId);
        if (!Directory.Exists(from) || HasAccount(toId)) return false;
        string to = FolderOf(toId);
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        return true;
    }

    /// <summary>Deletes everything saved for the account. False if there was nothing.</summary>
    public static bool DeleteAccount(string accountId)
    {
        string folder = FolderOf(accountId);
        if (!Directory.Exists(folder)) return false;
        Directory.Delete(folder, true);
        return true;
    }

    static ItemData ToData(Item item)
    {
        var data = new ItemData
        {
            Guid = item.Guid,
            BaseItemId = item.BaseItem.Id,
            BaseItemName = item.BaseItem.Name,
            Seed = item.Seed,
            RollVersion = item.RollVersion,
            Unverified = item.Unverified,
            Favorite = item.Favorite,
            Tags = item.Tags.ToString(),
            Rarity = item.Rarity.ToString(),
        };
        AddAffixes(item.BaseAffixes, data.BaseAffixes);
        AddAffixes(item.RollableAffixes, data.RollableAffixes);
        return data;
    }

    static void AddAffixes(List<Rolled> affixes, List<AffixData> data)
    {
        if (affixes == null) return;
        foreach (var rolled in affixes)
            if (rolled != null) data.Add(new AffixData { Affix = rolled.Affix.ToString(), Value = rolled.Value });
    }

    // The item rolled again from its seed, marked Unverified when something about it doesn't add up
    static Item FromData(ItemData data, IReadOnlyDictionary<string, RollableItem> itemsById, GenerationSettings settings, string path)
    {
        if (data == null) return null;
        if (string.IsNullOrEmpty(data.BaseItemId) || !itemsById.TryGetValue(data.BaseItemId, out var baseItem))
        {
            Debug.LogWarning($"{path}: no item with ID {data.BaseItemId} ({data.BaseItemName}) can drop anymore, skipping it.");
            return null;
        }
        if (data.RollVersion != RollableItem.CurrentRollVersion)
        {
            Debug.LogWarning($"{path}: {data.BaseItemName} ({data.Guid}) has roll version {data.RollVersion}, which can't be rolled " +
                             $"anymore (current is {RollableItem.CurrentRollVersion}); skipping it.");
            return null;
        }

        var item = baseItem.RollFromSeed(data.Seed, settings);
        item.Guid = data.Guid;
        item.Unverified = data.Unverified;
        item.Favorite = data.Favorite;
        item.Tags = !string.IsNullOrEmpty(data.Tags) && Enum.TryParse(data.Tags, out ItemTag tags) ? tags : ItemTag.None;

        var problems = ItemValidation.Check(item, settings);
        if (!Enum.TryParse(data.Rarity, out Rarity savedRarity) || savedRarity != item.Rarity)
            problems.Add($"saved as {data.Rarity}, but its seed rolls {item.Rarity}");
        if (problems.Count > 0)
        {
            item.Unverified = true;
            Debug.LogWarning($"{path}: {data.BaseItemName} ({data.Guid}) is marked Unverified: {string.Join("; ", problems)}.");
        }
        return item;
    }

    // ---------- Statistics ----------

    [Serializable]
    class StatisticsData
    {
        public int Version;
        public List<StatData> Account = new List<StatData>();
        public List<CharacterStatisticsData> Characters = new List<CharacterStatisticsData>();
    }

    [Serializable]
    class CharacterStatisticsData
    {
        public string Guid;
        public List<StatData> Stats = new List<StatData>();
    }

    [Serializable]
    class StatData
    {
        public string Stat;
        public string Subject;
        public string Name;
        public double Value;
    }

    static string StatisticsPath(string accountId) => Path.Combine(FolderOf(accountId), StatisticsFile);

    /// <summary>Writes the account's statistics and its characters'.</summary>
    public static void WriteStatistics(string accountId, AccountStatistics statistics)
    {
        var data = new StatisticsData { Version = StatisticsVersion };
        ToData(statistics.Account, data.Account);
        foreach (var (guid, set) in statistics.Characters)
        {
            var character = new CharacterStatisticsData { Guid = guid };
            ToData(set, character.Stats);
            data.Characters.Add(character);
        }
        Write(StatisticsPath(accountId), JsonUtility.ToJson(data, true));
    }

    /// <summary>
    /// Fills statistics from the account's save (nothing when it has none yet). A stat type that no longer exists is
    /// skipped. False when the save can't be read (it's then copied aside as .unreadable, since the next save replaces it).
    /// </summary>
    public static bool ReadStatistics(string accountId, AccountStatistics statistics)
    {
        string path = StatisticsPath(accountId);
        if (!File.Exists(path)) return true;

        StatisticsData data = null;
        try
        {
            data = JsonUtility.FromJson<StatisticsData>(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogError($"Couldn't read {path}: {exception.Message}");
        }
        if (data == null)
        {
            CopyAside(path);
            return false;
        }

        FromData(data.Account, statistics.Account, path);
        foreach (var character in data.Characters ?? new List<CharacterStatisticsData>())
            if (character != null && !string.IsNullOrEmpty(character.Guid))
                FromData(character.Stats, statistics.Character(character.Guid), path);
        return true;
    }

    static void ToData(StatisticsSet set, List<StatData> stats)
    {
        foreach (var entry in set.Entries)
            stats.Add(new StatData { Stat = entry.Type.ToString(), Subject = entry.Subject, Name = entry.Name, Value = entry.Value });
    }

    static void FromData(List<StatData> stats, StatisticsSet set, string path)
    {
        foreach (var stat in stats ?? new List<StatData>())
        {
            if (stat == null) continue;
            if (!Enum.TryParse(stat.Stat, out StatType type))
            {
                Debug.LogWarning($"{path}: unknown statistic '{stat.Stat}', skipping it.");
                continue;
            }
            set.Set(type, stat.Subject, stat.Name, stat.Value);
        }
    }

    static void CopyAside(string path)
    {
        try { File.Copy(path, path + ".unreadable", true); }
        catch (Exception exception) { Debug.LogError($"Couldn't copy {path} aside: {exception.Message}"); }
    }

    // Through a temporary file, so a crash mid-write can't leave half a save
    static void Write(string path, string json)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, json);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }
        catch (Exception exception)
        {
            Debug.LogError($"Couldn't save {path}: {exception.Message}");
        }
    }
}
