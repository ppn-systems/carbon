// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Rolls deterministic subterranean loot stacks for <c>CryptChest</c> containers using <see cref="IGameplayEntropy"/>
/// (ADR-077). Never touches <c>WorldSeed</c>.
/// </summary>
internal static class CavernChestLootRoller
{
    internal readonly record struct LootEntry(string Code, int Weight, int MinQty, int MaxQty);

    internal readonly record struct ResolvedEntry(ItemCatalogEntry Item, int Weight, int MinQty, int MaxQty);

    /// <summary>Immutable validated loot table resolved against an <see cref="ItemCatalog"/>.</summary>
    internal sealed class CavernChestLootTable
    {
        public CavernChestLootTable(ImmutableArray<ResolvedEntry> entries, int totalWeight)
        {
            this.Entries = entries;
            this.TotalWeight = totalWeight;
        }

        public ImmutableArray<ResolvedEntry> Entries { get; }

        public int TotalWeight { get; }
    }

    private static readonly LootEntry[] s_defaultPool =
    [
        new("gold_ore", 24, 2, 5),
        new("iron_ingot", 22, 2, 4),
        new("mana_crystal", 20, 2, 4),
        new("rough_gem", 16, 1, 3),
        new("greater_health_potion", 14, 1, 2),
        new("bone_shard", 14, 3, 6),
        new("soul_lantern", 8, 1, 1),
        new("dungeon_ward_elixir", 12, 1, 2),
        new("night_vision_potion", 12, 1, 2),
        new("home_recall_scroll", 10, 1, 1),
        new("marrow_cleansing_elixir", 6, 1, 1),
    ];

    /// <summary>Builds an immutable validated loot table from <paramref name="catalog"/>.</summary>
    public static CavernChestLootTable BuildTable(ItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        ImmutableArray<ResolvedEntry>.Builder builder = ImmutableArray.CreateBuilder<ResolvedEntry>(s_defaultPool.Length);
        int totalWeight = 0;

        for (int i = 0; i < s_defaultPool.Length; i++)
        {
            LootEntry entry = s_defaultPool[i];
            if (entry.Weight <= 0 ||
                !catalog.TryGetByCode(entry.Code, out ItemCatalogEntry? item) ||
                item.Id == 0U ||
                item.Id > ushort.MaxValue)
            {
                continue;
            }

            builder.Add(new ResolvedEntry(item, entry.Weight, entry.MinQty, entry.MaxQty));
            totalWeight += entry.Weight;
        }

        return new CavernChestLootTable(builder.ToImmutable(), totalWeight);
    }

    /// <summary>
    /// Rolls 4–6 subterranean loot stacks into <paramref name="destination"/> and returns the number of stacks written.
    /// </summary>
    public static int Roll(
        IGameplayEntropy entropy,
        ItemCatalog catalog,
        int tileX,
        int tileY,
        ulong tick,
        Span<StoredItemSlot> destination) =>
        Roll(entropy, BuildTable(catalog), tileX, tileY, tick, destination);

    /// <summary>
    /// Rolls 4–6 subterranean loot stacks from a pre-validated <paramref name="table"/> into
    /// <paramref name="destination"/> and returns the number of stacks written.
    /// </summary>
    public static int Roll(
        IGameplayEntropy entropy,
        CavernChestLootTable table,
        int tileX,
        int tileY,
        ulong tick,
        Span<StoredItemSlot> destination)
    {
        ArgumentNullException.ThrowIfNull(entropy);
        ArgumentNullException.ThrowIfNull(table);

        if (destination.IsEmpty || table.TotalWeight <= 0 || table.Entries.IsDefaultOrEmpty)
        {
            return 0;
        }

        GameplayKey key = entropy.KeyAt(tick);
        DeterministicRandom rng = key.CreateRandom(GameplayDomain.ChestLoot, (ulong)Chunk2D.PackKey(tileX, tileY), 0x4352595054UL);

        int desiredCount = Math.Min(destination.Length, rng.NextInt(4, 7));
        int written = 0;
        for (int r = 0; r < desiredCount; r++)
        {
            int pick = rng.NextInt(0, table.TotalWeight);
            int acc = 0;
            for (int i = 0; i < table.Entries.Length; i++)
            {
                ResolvedEntry entry = table.Entries[i];
                acc += entry.Weight;
                if (pick < acc)
                {
                    ItemCatalogEntry item = entry.Item;
                    if (item.MaxDurability > 0f)
                    {
                        ulong instanceId = rng.NextULong();
                        if (instanceId == 0UL)
                        {
                            instanceId = 1UL;
                        }

                        destination[written++] = new StoredItemSlot(
                            (ushort)item.Id,
                            Quantity: 1,
                            InstanceId: instanceId,
                            Durability: item.MaxDurability);
                    }
                    else
                    {
                        int qty = Math.Clamp(rng.NextInt(entry.MinQty, entry.MaxQty + 1), 1, Math.Max(1, item.MaxStack));
                        destination[written++] = new StoredItemSlot((ushort)item.Id, qty);
                    }

                    break;
                }
            }
        }

        return written;
    }
}
