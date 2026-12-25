// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Storage;

/// <summary>
/// Unmanaged snapshot of one item stack stored inside a placed chest (<see cref="ChestState"/>, ADR-072).
/// Preserves equipment instance ids, durability, forge upgrade level, freshness countdown, and enchant lines without
/// adding a dependency from <c>Carbon.Maps</c> onto <c>Carbon.Items</c>.
/// </summary>
/// <param name="ItemId">Catalog item id (<c>0</c> when empty).</param>
/// <param name="Quantity">Units in the stack.</param>
/// <param name="InstanceId">Unique instance identifier for non-stackable gear (<c>0</c> for stackables).</param>
/// <param name="Durability">Remaining durability for gear/tools.</param>
/// <param name="UpgradeLevel">Forge enhancement level (<c>0..10</c>).</param>
/// <param name="FreshnessSeconds">Remaining freshness seconds for perishable food (<c>0</c> otherwise).</param>
/// <param name="EnchantLines">Packed enchantment lines (ADR-052).</param>
/// <param name="EnchantCount">Total enchants applied to the item.</param>
/// <param name="Sockets">The packed gems set in the item (ADR-093).</param>
public readonly record struct StoredItemSlot(
    ushort ItemId,
    int Quantity,
    ulong InstanceId = 0UL,
    float Durability = 0f,
    byte UpgradeLevel = 0,
    float FreshnessSeconds = 0f,
    ulong EnchantLines = 0UL,
    byte EnchantCount = 0,
    ushort Sockets = 0)
{
    /// <summary>Gets an empty chest slot.</summary>
    public static StoredItemSlot Empty => default;

    /// <summary>Gets a value indicating whether the slot holds no items.</summary>
    public bool IsEmpty => this.ItemId == 0 || this.Quantity <= 0;

    /// <summary>
    /// Gets a value indicating whether the slot holds plain goods: no forge level, no enchantment, no gem and no identity of
    /// its own (ADR-123 D4).
    /// </summary>
    public bool IsPlain => this.InstanceId == 0UL && this.UpgradeLevel == 0 && this.EnchantLines == 0UL && this.EnchantCount == 0 && this.Sockets == 0;

    /// <summary>Gets a value indicating whether stacks of this item can merge by <see cref="ItemId"/>.</summary>
    public bool IsStackable => this.IsPlain;
}
