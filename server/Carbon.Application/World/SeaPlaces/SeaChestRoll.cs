// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Core;
using Carbon.Creatures;
using Carbon.Economy.Loot;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>Rolls what one fill of a sea chest holds, for the stage of the ground, by the secret key (ADR-211 D5).</summary>
internal sealed class SeaChestRoll(IGameplayEntropy entropy, WorldTables tables, CreatureSystems creatures)
{
    /// <summary>Loot table of the sea chest (server-only, <c>loot.json</c>).</summary>
    public const string TableId = "sea_chest";

    /// <summary>The most stacks one fill holds: the drops and a treasure map.</summary>
    public const int MaxStacks = KillLoot.MaxStacksPerKill + 1;

    /// <summary>Writes the stacks into <paramref name="held"/>; false when the server has nothing to fill with.</summary>
    public bool TryRoll(SeaPlace place, int x, int y, ulong tick, Span<StoredItemSlot> held, out int count, out long gold)
    {
        count = 0;
        gold = 0;
        if (tables.Loot is not { } catalog || !catalog.TryGet(TableId, out LootTable? table) ||
            tables.Treasure is not { } treasure)
        {
            return false;
        }

        ushort level = (ushort)Math.Clamp(creatures.Spawner.GetAreaLevel(place.Centre), 1, ushort.MaxValue);
        ulong sourceId = (ulong)TileKey.Pack(x, y);
        DeterministicRandom random = LootRoller.CreateRandom(entropy.KeyAt(tick), tick, sourceId);
        LootContext context = new(level, level, IsElite: true); // Gold is certain, not a per-kill chance.
        LootPityState pity = default;
        Span<LootDrop> drops = stackalloc LootDrop[KillLoot.MaxStacksPerKill];
        LootRollOutcome rolled = LootRoller.Roll(table, context, ref random, ref pity, drops);
        for (int i = 0; i < rolled.ItemCount; i++)
        {
            held[count++] = new StoredItemSlot((ushort)drops[i].ItemId, drops[i].Quantity);
        }

        if (random.NextFloat() < treasure.Settings.SeaPlaces.MapChance)
        {
            held[count++] = new StoredItemSlot((ushort)treasure.MapForLevel(level).ItemId, 1);
        }

        gold = rolled.Gold;
        return true;
    }
}
