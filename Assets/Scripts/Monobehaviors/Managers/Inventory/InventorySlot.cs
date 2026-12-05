using Equipment;
using System;
using UnityEngine;

public class InventorySlot : MonoBehaviour
{
    public ItemType SlotType;
    [Tooltip("The Guid of the copy in the account's ItemDatabase this slot shows. Equip through InventoryManager.Equip.")]
    public string EquippedGuid;

    /// <summary>Raised after the equipped copy was set or removed.</summary>
    public event Action<InventorySlot> Changed;

    /// <summary>The copy in the account database with EquippedGuid, or null.</summary>
    public Item EquippedItem => AccountManager.Instance != null ? AccountManager.Instance.Items.Find(EquippedGuid) : null;

    /// <summary>True when nothing is set or the database has no copy with that Guid.</summary>
    public bool IsEmpty => EquippedItem == null;

    /// <summary>Sets the copy without checks; InventoryManager.Equip validates first.</summary>
    public void SetGuid(string guid)
    {
        EquippedGuid = string.IsNullOrEmpty(guid) ? null : guid;
        Changed?.Invoke(this);
    }

    public void Clear() => SetGuid(null);
}
