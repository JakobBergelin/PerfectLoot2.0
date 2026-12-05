using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Equipment
{
    /// <summary>
    /// The account's found items: one entry per item kind and rarity (Normal, Magic and Rare for standard items, one
    /// for Legendary/Unique), each holding up to Cap copies (1 to start; more slots are bought later). Every copy is its
    /// own item with its own Guid, favorite and tags. Characters' inventory slots point to copies by Guid, so one copy
    /// can be worn by many characters. Saved by AccountManager after every change.
    /// </summary>
    [Serializable]
    public class ItemDatabase
    {
        public const int StartingCap = 1;
        /// <summary>The most slots an entry can have: the starting one plus three bought with gold.</summary>
        public const int MaxCap = 4;

        [Serializable]
        public class Entry
        {
            public ItemKey Key;
            [Tooltip("The copies found, oldest first")]
            public List<Item> Copies = new List<Item>();
            [Tooltip("How many copies this kind and rarity can hold")]
            public int Cap = StartingCap;
            [Tooltip("Salvage tokens of this kind and rarity: one for every copy or drop of it salvaged")]
            public int Tokens;

            public bool IsEmpty => Copies.Count == 0;
            public bool IsFull => Copies.Count >= Cap;
            public bool CanUnlock => Cap < MaxCap;
        }

        public List<Entry> Entries = new List<Entry>();

        /// <summary>Raised after an entry's copies (or one copy's favorite or tags, or the cap, or its tokens) changed.</summary>
        public event Action<ItemKey> ItemChanged;

        /// <summary>Raised after a copy was replaced by a new item (old Guid, new Guid): whoever wore it wears the new one.</summary>
        public event Action<string, string> ItemReplaced;

        readonly Dictionary<ItemKey, Entry> _lookup = new Dictionary<ItemKey, Entry>();
        readonly Dictionary<string, Item> _byGuid = new Dictionary<string, Item>();

        /// <summary>Creates an empty entry for every rarity of every given item kind, sorted by slot, name and rarity.</summary>
        public void Initialize(IEnumerable<RollableItem> kinds)
        {
            Entries.Clear();
            _lookup.Clear();
            _byGuid.Clear();
            foreach (var kind in kinds.Where(kind => kind != null).Distinct()
                                      .OrderBy(kind => kind.ItemType).ThenBy(kind => kind.Name))
            {
                foreach (var rarity in kind.PossibleRarities)
                {
                    var entry = new Entry { Key = new ItemKey(kind, rarity) };
                    Entries.Add(entry);
                    _lookup[entry.Key] = entry;
                }
            }
        }

        public bool Contains(ItemKey key) => _lookup.ContainsKey(key);

        /// <summary>The entry for this key, or null when the key isn't in the database.</summary>
        public Entry EntryOf(ItemKey key) => _lookup.TryGetValue(key, out var entry) ? entry : null;

        /// <summary>The copies of this kind and rarity, oldest first (none for unknown keys).</summary>
        public IReadOnlyList<Item> CopiesOf(ItemKey key) => EntryOf(key)?.Copies ?? (IReadOnlyList<Item>)Array.Empty<Item>();

        /// <summary>The copy with this Guid, or null.</summary>
        public Item Find(string guid) => !string.IsNullOrEmpty(guid) && _byGuid.TryGetValue(guid, out var item) ? item : null;

        /// <summary>All keys for one slot, in database order.</summary>
        public IEnumerable<ItemKey> KeysFor(ItemType slot) =>
            Entries.Where(entry => entry.Key.BaseItem.ItemType == slot).Select(entry => entry.Key);

        /// <summary>
        /// Adds a rolled item as a new copy. Fails for unknown kinds or rarities, items without a Guid or with one the
        /// database already has, and full entries (unless ignoreCap: loading never drops saved items).
        /// </summary>
        public bool Add(Item item, bool ignoreCap = false)
        {
            var entry = Check(item);
            if (entry == null) return false;
            if (entry.IsFull && !ignoreCap) return false;
            entry.Copies.Add(item);
            _byGuid[item.Guid] = item;
            ItemChanged?.Invoke(entry.Key);
            return true;
        }

        /// <summary>Puts a new item in the place of the copy with oldGuid (same kind and rarity). Raises ItemReplaced.</summary>
        public bool Replace(string oldGuid, Item item)
        {
            var old = Find(oldGuid);
            var entry = Check(item);
            if (old == null || entry == null || ItemKey.Of(old) != entry.Key) return false;
            entry.Copies[entry.Copies.IndexOf(old)] = item;
            _byGuid.Remove(oldGuid);
            _byGuid[item.Guid] = item;
            ItemReplaced?.Invoke(oldGuid, item.Guid);
            ItemChanged?.Invoke(entry.Key);
            return true;
        }

        /// <summary>Removes the copy with this Guid. AccountManager.Salvage checks whether it may be removed first.</summary>
        public bool Remove(string guid)
        {
            var item = Find(guid);
            var entry = item != null ? EntryOf(ItemKey.Of(item)) : null;
            if (entry == null) return false;
            entry.Copies.Remove(item);
            _byGuid.Remove(guid);
            ItemChanged?.Invoke(entry.Key);
            return true;
        }

        /// <summary>
        /// Testing: adds the item, or when its entry is full puts it in the place of the newest copy (whoever wore that
        /// one wears the new item).
        /// </summary>
        public bool Put(Item item)
        {
            var entry = Check(item);
            if (entry == null) return false;
            return entry.IsFull && entry.Copies.Count > 0 ? Replace(entry.Copies[entry.Copies.Count - 1].Guid, item) : Add(item);
        }

        /// <summary>How many copies the entry can hold (1 to MaxCap).</summary>
        public void SetCap(ItemKey key, int cap)
        {
            var entry = EntryOf(key);
            if (entry == null) return;
            entry.Cap = Mathf.Clamp(cap, StartingCap, MaxCap);
            ItemChanged?.Invoke(key);
        }

        public void SetTokens(ItemKey key, int tokens)
        {
            var entry = EntryOf(key);
            if (entry == null) return;
            entry.Tokens = Mathf.Max(0, tokens);
            ItemChanged?.Invoke(key);
        }

        public void AddToken(ItemKey key) => SetTokens(key, (EntryOf(key)?.Tokens ?? 0) + 1);

        public void SetFavorite(string guid, bool favorite)
        {
            var item = Find(guid);
            if (item == null || item.Favorite == favorite) return;
            item.Favorite = favorite;
            ItemChanged?.Invoke(ItemKey.Of(item));
        }

        public void SetTags(string guid, ItemTag tags)
        {
            var item = Find(guid);
            if (item == null || item.Tags == tags) return;
            item.Tags = tags;
            ItemChanged?.Invoke(ItemKey.Of(item));
        }

        // The entry a new item goes in, or null (with a warning) when it can't be stored
        Entry Check(Item item)
        {
            if (item == null || item.BaseItem == null) return null;
            var key = ItemKey.Of(item);
            var entry = EntryOf(key);
            if (entry == null)
            {
                Debug.LogWarning($"ItemDatabase has no entry for {key} (not in a loot table, or not a rarity it can have).");
                return null;
            }
            if (string.IsNullOrEmpty(item.Guid) || _byGuid.ContainsKey(item.Guid))
            {
                Debug.LogWarning($"ItemDatabase: {key} has {(string.IsNullOrEmpty(item.Guid) ? "no Guid" : "a Guid it already has")}, so it can't be stored.");
                return null;
            }
            return entry;
        }
    }
}
