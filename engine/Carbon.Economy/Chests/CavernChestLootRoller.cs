// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Chests;

/// <summary>
/// Rolls the stacks of a crypt chest or a miner's cache using <see cref="IGameplayEntropy"/>
/// (ADR-077). Never touches <c>WorldSeed</c>.
/// </summary>
public static class CavernChestLootRoller
{
    /// <summary>
    /// Rolls as many stacks as <paramref name="stacks"/> allows from a pool into
    /// <paramref name="destination"/> and returns the number of stacks written. The fill time is part of the roll, so two
    /// fills of one chest differ (ADR-126 D4); each kind of chest has its own domain.
    /// </summary>
    public static int Roll(
        IGameplayEntropy entropy,
        ChestLootPool table,
        ulong domain,
        (int Min, int Max) stacks,
        in ChestFill fill,
        Span<StoredItemSlot> destination)
    {
        ArgumentNullException.ThrowIfNull(entropy);
        ArgumentNullException.ThrowIfNull(table);

        if (destination.IsEmpty)
        {
            return 0;
        }

        (int tileX, int tileY, ulong tick, long filledAtUnixMs) = fill;
        GameplayKey key = entropy.KeyAt(tick);
        DeterministicRandom rng = key.CreateRandom(domain, (ulong)TileKey.Pack(tileX, tileY), (ulong)filledAtUnixMs);

        int count = Math.Min(destination.Length, rng.NextInt(stacks.Min, stacks.Max + 1));
        for (int i = 0; i < count; i++)
        {
            destination[i] = table.Pick(ref rng).RollStack(ref rng);
        }

        return count;
    }
}
