// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Treasure;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Rolls the stacks of a crypt chest or a miner's cache using <see cref="IGameplayEntropy"/>
/// (ADR-077). Never touches <c>WorldSeed</c>.
/// </summary>
internal static class CavernChestLootRoller
{
    /// <summary>
    /// Rolls as many stacks as <paramref name="stacks"/> allows from a pool into
    /// <paramref name="destination"/> and returns the number of stacks written. The fill time is part of the roll, so two
    /// fills of one chest differ (ADR-126 D4); each kind of chest has its own domain.
    /// </summary>
    public static int Roll(
        IGameplayEntropy entropy,
        MineLootPool table,
        ulong domain,
        (int Min, int Max) stacks,
        int tileX,
        int tileY,
        ulong tick,
        long filledAtUnixMs,
        Span<StoredItemSlot> destination)
    {
        ArgumentNullException.ThrowIfNull(entropy);
        ArgumentNullException.ThrowIfNull(table);

        if (destination.IsEmpty || table.TotalWeight <= 0)
        {
            return 0;
        }

        GameplayKey key = entropy.KeyAt(tick);
        DeterministicRandom rng = key.CreateRandom(domain, (ulong)TileKey.Pack(tileX, tileY), (ulong)filledAtUnixMs);

        int desiredCount = Math.Min(destination.Length, rng.NextInt(stacks.Min, stacks.Max + 1));
        int written = 0;
        for (int r = 0; r < desiredCount; r++)
        {
            WeightedPick pick = WeightedPick.Draw(table.TotalWeight, ref rng);
            for (int i = 0; i < table.Entries.Length; i++)
            {
                MineLootEntry entry = table.Entries[i];
                if (pick.Takes(entry.Weight))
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
                        int qty = Math.Clamp(rng.NextInt(entry.Min, entry.Max + 1), 1, Math.Max(1, item.MaxStack));
                        destination[written++] = new StoredItemSlot((ushort)item.Id, qty);
                    }

                    break;
                }
            }
        }

        return written;
    }
}
