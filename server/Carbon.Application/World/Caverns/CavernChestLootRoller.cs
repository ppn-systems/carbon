// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    private readonly record struct LootEntry(string Code, int Weight, int MinQty, int MaxQty, bool Optional = false);

    private static readonly LootEntry[] s_pool =
    [
        new("gold_ore", 24, 2, 5),
        new("iron_ingot", 22, 2, 4),
        new("mana_crystal", 20, 2, 4),
        new("rough_gem", 16, 1, 3),
        new("greater_health_potion", 14, 1, 2),
        new("bone_shard", 14, 3, 6),
        new("soul_lantern", 8, 1, 1, Optional: true),
        new("dungeon_ward_elixir", 12, 1, 2, Optional: true),
        new("night_vision_potion", 12, 1, 2, Optional: true),
        new("home_recall_scroll", 10, 1, 1, Optional: true),
    ];

    /// <summary>
    /// Rolls 4–6 subterranean loot stacks into <paramref name="destination"/> and returns the number of stacks written.
    /// </summary>
    public static int Roll(
        IGameplayEntropy entropy,
        ItemCatalog catalog,
        int tileX,
        int tileY,
        ulong tick,
        Span<StoredItemSlot> destination)
    {
        ArgumentNullException.ThrowIfNull(entropy);
        ArgumentNullException.ThrowIfNull(catalog);

        if (destination.IsEmpty)
        {
            return 0;
        }

        GameplayKey key = entropy.KeyAt(tick);
        DeterministicRandom rng = key.CreateRandom(GameplayDomain.ChestLoot, (ulong)Chunk2D.PackKey(tileX, tileY), 0x4352595054UL);

        int totalWeight = 0;
        for (int i = 0; i < s_pool.Length; i++)
        {
            if (catalog.TryGetByCode(s_pool[i].Code, out _))
            {
                totalWeight += s_pool[i].Weight;
            }
        }

        if (totalWeight <= 0)
        {
            return 0;
        }

        int desiredCount = Math.Min(destination.Length, rng.NextInt(4, 7));
        int written = 0;
        for (int r = 0; r < desiredCount; r++)
        {
            int pick = rng.NextInt(0, totalWeight);
            int acc = 0;
            for (int i = 0; i < s_pool.Length; i++)
            {
                LootEntry entry = s_pool[i];
                if (!catalog.TryGetByCode(entry.Code, out ItemCatalogEntry? item) ||
                    item.Id == 0U ||
                    item.Id > ushort.MaxValue)
                {
                    continue;
                }

                acc += entry.Weight;
                if (pick < acc)
                {
                    int qty = Math.Clamp(rng.NextInt(entry.MinQty, entry.MaxQty + 1), 1, Math.Max(1, item.MaxStack));
                    destination[written++] = new StoredItemSlot((ushort)item.Id, qty);
                    break;
                }
            }
        }

        return written;
    }
}
