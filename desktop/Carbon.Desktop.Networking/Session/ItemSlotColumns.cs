// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The one reader of items sent as columns, one row per item. A column that is absent or stops short of a row gives that
/// row zero. The caller says which id and quantity the row has, because their columns decide how many rows there are.
/// </summary>
internal readonly record struct ItemSlotColumns(
    float[]? Durabilities,
    byte[]? UpgradeLevels,
    ulong[]? EnchantLines,
    byte[]? EnchantCounts,
    ushort[]? Sockets,
    float[]? FreshnessSeconds = null)
{
    /// <summary>Builds the item of one row.</summary>
    /// <param name="row">The row in the columns.</param>
    /// <param name="itemId">The item of the row.</param>
    /// <param name="quantity">How many the row holds.</param>
    /// <returns>The item, or <see cref="ItemSlot.Empty"/> when the row has no item or no quantity.</returns>
    public ItemSlot Read(int row, uint itemId, int quantity) =>
        new WireItem(
            At(this.Durabilities, row),
            At(this.UpgradeLevels, row),
            At(this.EnchantLines, row),
            At(this.EnchantCounts, row),
            At(this.Sockets, row),
            At(this.FreshnessSeconds, row)).Read(itemId, quantity);

    private static T At<T>(T[]? column, int row)
        where T : struct => column is not null && row < column.Length ? column[row] : default;
}
