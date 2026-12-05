using System.Collections.Generic;
using System.Linq;
using Equipment;
using LevelGeneration;
using Loottables;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Items and gold lying on the ground (dungeon kills and completion, DungeonManager). GroundLootHUD shows a label for each;
/// clicking it within PickupRange, or Interact for the nearest one, picks the item up: it's given to AccountManager right
/// away and waits in its drop queue for review (the item collection, ItemDatabasePanelHUD). Items left on the ground are lost when the scene changes (every
/// scene load makes a new world).
/// Gold is picked up by walking over it: within GoldPickupRange plus the player's Pickup Range stat, it goes to the account.
/// Kept between scenes (GameBootstrap's rig).
/// </summary>
public class GroundLootManager : MonoBehaviour
{
    public class GroundItem
    {
        public Item Item;
        public Vector3 Position;
    }

    public class GroundGold
    {
        public long Amount;
        public Vector3 Position;
    }

    public static GroundLootManager Instance;

    [Tooltip("Meters (along the ground) from the player within which a dropped item can be picked up")]
    public float PickupRange = 6f;
    [Tooltip("Meters (along the ground) from the player within which gold is picked up by walking over it, before their Pickup Range stat")]
    public float GoldPickupRange = 1.5f;
    [Tooltip("Items from one drop land this many meters around its point, at least")]
    public float ScatterMin = 0.4f;
    [Tooltip("Items from one drop land this many meters around its point, at most")]
    public float ScatterMax = 1.6f;

    readonly List<GroundItem> _items = new List<GroundItem>();
    readonly List<GroundGold> _gold = new List<GroundGold>();
    World _world;

    /// <summary>The items on the ground, oldest first.</summary>
    public IReadOnlyList<GroundItem> Items => _items;

    /// <summary>The gold piles on the ground, oldest first.</summary>
    public IReadOnlyList<GroundGold> Gold => _gold;

    /// <summary>Changes whenever an item or gold lands or is picked up (GroundLootHUD rebuilds its labels).</summary>
    public int Version { get; private set; }

    /// <summary>Items picked up in this scene.</summary>
    public int PickedUp { get; private set; }

    /// <summary>Raised when an item is picked up, after it's off the ground (GroundLootVfx bursts there).</summary>
    public event System.Action<GroundItem> ItemPickedUp;

    /// <summary>Raised when gold is picked up, after it's off the ground (GroundLootVfx bursts there).</summary>
    public event System.Action<GroundGold> GoldPickedUp;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        // A new world is a new scene: what was left on the ground is gone
        var world = World.DefaultGameObjectInjectionWorld;
        if (world != _world)
        {
            _world = world;
            _items.Clear();
            _gold.Clear();
            PickedUp = 0;
            Version++;
        }
        for (int i = 0; i < GameInput.MaxPlayers; i++) PickUpGold(i);
    }

    // Every gold pile within this local player's gold pickup range goes to the account
    void PickUpGold(int playerIndex)
    {
        if (_gold.Count == 0 || !TryGetPlayer(playerIndex, out var player, out var stats)) return;
        var account = AccountManager.Instance;
        if (account == null) return;
        float range = Mathf.Max(0f, GoldPickupRange + stats.PickupRange);
        for (int i = _gold.Count - 1; i >= 0; i--)
        {
            var gold = _gold[i];
            var offset = new Vector2(gold.Position.x - player.x, gold.Position.z - player.z);
            if (offset.sqrMagnitude > range * range) continue;
            _gold.RemoveAt(i);
            Version++;
            account.AddGold(gold.Amount);
            GoldGained?.Invoke(gold.Amount, gold.Position);
            GoldPickedUp?.Invoke(gold);
        }
    }

    /// <summary>Raised when gold is picked up, with where it lay (CombatTextHUD shows "+5 gold" there).</summary>
    public event System.Action<long, Vector3> GoldGained;

    /// <summary>
    /// Rolls the table: drops every item it gives around the point, and its gold in one pile there (picked up by walking
    /// over it, for the account shared by the machine's players; every machine rolls its own drops).
    /// </summary>
    public void DropFromTable(LootTable table, Vector3 point)
    {
        if (table == null) return;
        var loot = LootGenerationManager.Instance;
        var account = AccountManager.Instance;
        if (loot == null || account == null)
        {
            Debug.LogWarning("GroundLootManager: no LootGenerationManager or AccountManager, so nothing drops.", this);
            return;
        }

        var rolled = table.Explore();
        long gold = 0;
        foreach (var drop in rolled)
            if (drop.LootType == LootType.Gold) gold += Mathf.Max(0, drop.Quantity);
        if (gold > 0)
        {
            _gold.Add(new GroundGold { Amount = gold, Position = LandingSpot(point) });
            Version++;
        }

        foreach (var candidate in rolled.OfType<Item>())
        {
            if (candidate.BaseItem == null) continue;
            var item = loot.RollItem(candidate.BaseItem);
            // Only items the account's database has entries for can be kept (LootGenerationManager's tables)
            if (!account.Items.Contains(ItemKey.Of(item)))
            {
                Debug.LogWarning($"GroundLootManager: {table.name} dropped {ItemKey.Of(item)}, which isn't in LootGenerationManager's loot tables, " +
                                 "so it can't be kept. Skipping it.", table);
                continue;
            }
            Drop(item, point);
        }
    }

    /// <summary>Puts the item on the ground near the point.</summary>
    public void Drop(Item item, Vector3 point)
    {
        if (item == null) return;
        _items.Add(new GroundItem { Item = item, Position = LandingSpot(point) });
        Version++;
    }

    // A random spot around the point, on the floor there; the point's height where there's none (over a wall or water)
    Vector3 LandingSpot(Vector3 point)
    {
        float angle = Random.value * Mathf.PI * 2f;
        float distance = Mathf.Lerp(ScatterMin, Mathf.Max(ScatterMin, ScatterMax), Mathf.Sqrt(Random.value));
        var position = point + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;

        var world = World.DefaultGameObjectInjectionWorld;
        if (world != null && world.IsCreated && GroundPlacement.TryGetCollisionWorld(world.EntityManager, out CollisionWorld collisionWorld) &&
            GroundPlacement.TryFindGround(collisionWorld, position, out var ground) && Mathf.Abs(ground.y - point.y) < 2f)
            position = ground;
        else
            position.y = point.y;
        return position;
    }

    /// <summary>Puts the item on the ground near a local player (player 1 by default), if they're in the level.</summary>
    public void DropNearPlayer(Item item, int playerIndex = 0)
    {
        if (TryGetPlayer(playerIndex, out var player)) Drop(item, player);
    }

    /// <summary>True when any player stands within PickupRange of the item.</summary>
    public bool InReachOfAnyone(GroundItem item)
    {
        for (int i = 0; i < GameInput.MaxPlayers; i++)
            if (InReach(item, i)) return true;
        return false;
    }

    /// <summary>True when this local player stands within PickupRange of the item.</summary>
    public bool InReach(GroundItem item, int playerIndex)
    {
        if (item == null || !TryGetPlayer(playerIndex, out var player)) return false;
        var offset = new Vector2(item.Position.x - player.x, item.Position.z - player.z);
        return offset.sqrMagnitude <= PickupRange * PickupRange;
    }

    /// <summary>The item in reach nearest this local player (what their Interact picks up), or null.</summary>
    public GroundItem NearestInReach(int playerIndex)
    {
        if (!TryGetPlayer(playerIndex, out var player)) return null;
        GroundItem nearest = null;
        float nearestDistance = PickupRange * PickupRange;
        foreach (var item in _items)
        {
            var offset = new Vector2(item.Position.x - player.x, item.Position.z - player.z);
            if (offset.sqrMagnitude > nearestDistance) continue;
            nearestDistance = offset.sqrMagnitude;
            nearest = item;
        }
        return nearest;
    }

    /// <summary>
    /// This local player picks the item up if it's in their reach: it's the account's now (AccountManager.ReceiveDrop),
    /// shared by both players. False otherwise.
    /// </summary>
    public bool PickUp(GroundItem item, int playerIndex)
    {
        if (!_items.Contains(item) || !InReach(item, playerIndex)) return false;
        var account = AccountManager.Instance;
        if (account == null) return false;
        _items.Remove(item);
        PickedUp++;
        Version++;
        account.ReceiveDrop(item.Item);
        ItemPickedUp?.Invoke(item);
        return true;
    }

    static bool TryGetPlayer(int playerIndex, out float3 position) => TryGetPlayer(playerIndex, out position, out _);

    static bool TryGetPlayer(int playerIndex, out float3 position, out StatBlock stats)
    {
        position = default;
        stats = default;
        var characterManager = CharacterManager.For(playerIndex);
        var world = World.DefaultGameObjectInjectionWorld;
        if (characterManager == null || world == null || !world.IsCreated) return false;
        var entityManager = world.EntityManager;
        var player = characterManager.Player;
        if (player == Entity.Null || !entityManager.Exists(player) || !entityManager.HasComponent<LocalTransform>(player)) return false;
        position = entityManager.GetComponentData<LocalTransform>(player).Position;
        if (entityManager.HasComponent<CalculatedStats>(player)) stats = entityManager.GetComponentData<CalculatedStats>(player).Value;
        return true;
    }
}
