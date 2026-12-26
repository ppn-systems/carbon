// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Data.Common;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The columns of one item stack, as the auction and the guild vault save it: the list, its reader and its parameters.</summary>
internal static class ItemColumns
{
    /// <summary>The columns, in the order <see cref="Read"/> takes them.</summary>
    public const string List = "item_id, quantity, instance_id, durability, upgrade_level, freshness_seconds, enchant_lines, enchant_count, sockets";

    /// <summary>The parameters of <see cref="List"/> in an insert, in the same order.</summary>
    public const string Values = "@item, @quantity, @instance, @durability, @upgrade, @freshness, @lines, @count, @sockets";

    /// <summary>Reads a stack whose first column is <paramref name="first"/>.</summary>
    public static ItemSlot Read(DbDataReader reader, int first) => new(
        (uint)reader.Number(first),
        (int)reader.Number(first + 1),
        unchecked((ulong)reader.Number(first + 2)),
        reader.GetFloat(first + 3),
        (byte)reader.Number(first + 4),
        reader.GetFloat(first + 5),
        new ItemEnchantments(unchecked((ulong)reader.Number(first + 6)), (byte)reader.Number(first + 7)),
        new ItemSockets((ushort)reader.Number(first + 8)));

    /// <summary>The values of <see cref="Values"/> for one stack.</summary>
    public static (string Name, object Value)[] Parameters(in ItemSlot item) =>
    [
        ("@item", (int)item.ItemId),
        ("@quantity", item.Quantity),
        ("@instance", unchecked((long)item.InstanceId)),
        ("@durability", item.Durability),
        ("@upgrade", (int)item.UpgradeLevel),
        ("@freshness", item.FreshnessSeconds),
        ("@lines", unchecked((long)item.Enchantments.PackedLines)),
        ("@count", (int)item.Enchantments.AppliedCount),
        ("@sockets", (int)item.Sockets.Packed),
    ];
}
