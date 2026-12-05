using System;

namespace Equipment
{
    /// <summary>
    /// Marks a player puts on their item copies to keep track of them, shown as the element icons (easy to pick with a
    /// controller; no names to type). A copy can have several.
    /// </summary>
    [Flags]
    public enum ItemTag
    {
        None = 0,
        Physical = 1 << 0,
        Fire = 1 << 1,
        Cold = 1 << 2,
        Lightning = 1 << 3,
        Poison = 1 << 4,
    }

    public static class ItemTags
    {
        /// <summary>Every tag, in the order they're shown.</summary>
        public static readonly ItemTag[] All = { ItemTag.Physical, ItemTag.Fire, ItemTag.Cold, ItemTag.Lightning, ItemTag.Poison };
    }
}
