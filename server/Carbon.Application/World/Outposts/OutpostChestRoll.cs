// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Core;
using Carbon.Creatures;
using Carbon.Economy.Loot;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Outposts;

/// <summary>
/// What the old chest of a fallen place holds (ADR-205 D9): rolled with the secret key for the stage of the ground.
/// </summary>
internal sealed class OutpostChestRoll(IGameplayEntropy entropy, IWorldClock clock, WorldTables tables, CreatureSystems creatures)
{
    /// <summary>Loot table of the old chest (server-only, <c>loot.json</c>).</summary>
    public const string TableId = "outpost_chest";

    /// <summary>The most stacks a chest is given.</summary>
    public const int MostStacks = KillLoot.MaxStacksPerKill + 1;

    /// <summary>Rolls the chest of the place that stands on the tile. <see langword="false"/> without a table.</summary>
    public bool TryRoll(OutpostPlace place, int x, int y, Span<StoredItemSlot> held, out int count, out long gold)
    {
        count = 0;
        gold = 0;
        if (tables.Loot is not { } catalog || !catalog.TryGet(TableId, out LootTable? table))
        {
            return false;
        }

        ulong tick = clock.CurrentTick;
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

        if (tables.Treasure is { } treasure && treasure.RollOutpostChestMap(ref random))
        {
            held[count++] = new StoredItemSlot((ushort)treasure.MapForLevel(level).ItemId, 1);
        }

        gold = rolled.Gold;
        return true;
    }
}
