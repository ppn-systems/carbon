// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;
using Carbon.Maps.Building.Storage;

namespace Carbon.Host.Networking.Columns;

/// <summary>
/// The one writer of the item columns of a packet: a row per stack. A column a packet does not carry is empty and is
/// not written.
/// </summary>
internal readonly record struct ItemColumns(
    ushort[] ItemIds,
    int[] Quantities,
    float[] Durabilities,
    byte[] UpgradeLevels,
    float[] FreshnessSeconds,
    ulong[] EnchantLines,
    byte[] EnchantCounts,
    ushort[] Sockets)
{
    public static ItemColumns Create(int rows, bool quantities = true, bool freshness = false) => new(
        new ushort[rows],
        quantities ? new int[rows] : [],
        new float[rows],
        new byte[rows],
        freshness ? new float[rows] : [],
        new ulong[rows],
        new byte[rows],
        new ushort[rows]);

    public void Set(int row, in ItemSlot item) => this.Set(
        row, (ushort)item.ItemId, item.Quantity, item.Durability, item.UpgradeLevel, item.FreshnessSeconds,
        item.Enchantments.PackedLines, item.Enchantments.AppliedCount, item.Sockets.Packed);

    public void Set(int row, in StoredItemSlot item) => this.Set(
        row, item.ItemId, item.Quantity, item.Durability, item.UpgradeLevel, item.FreshnessSeconds,
        item.EnchantLines, item.EnchantCount, item.Sockets);

    private void Set(
        int row, ushort itemId, int quantity, float durability, byte upgradeLevel, float freshnessSeconds,
        ulong enchantLines, byte enchantCount, ushort sockets)
    {
        this.ItemIds[row] = itemId;
        this.Durabilities[row] = durability;
        this.UpgradeLevels[row] = upgradeLevel;
        this.EnchantLines[row] = enchantLines;
        this.EnchantCounts[row] = enchantCount;
        this.Sockets[row] = sockets;
        if (this.Quantities.Length != 0)
        {
            this.Quantities[row] = quantity;
        }

        if (this.FreshnessSeconds.Length != 0)
        {
            this.FreshnessSeconds[row] = freshnessSeconds;
        }
    }
}
