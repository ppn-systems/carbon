// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Storage;
using Carbon.Creatures;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Economy.Treasure;
using Carbon.Maps.Building.Storage;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>
/// What the fall of the last guard does to the chest (ADR-211 D4, D5): an empty one is filled by the secret key for the
/// stage of the ground, its gold thrown out among those who are there; one with something left is let alone. Either way
/// the time of the fall is written on it. Call under the world lock.
/// </summary>
internal sealed class SeaChestFill(
    IGameplayEntropy entropy,
    IWorldClock clock,
    TimeProvider time,
    WorldTables tables,
    ClaimedThrows throws,
    CreatureSystems creatures,
    ChestContents chests,
    WorldPersistenceFlusher flusher,
    PlayerRegistry players,
    WorldSimulation simulation,
    float tileSize)
{
    /// <summary>Loot table of the sea chest (server-only, <c>loot.json</c>).</summary>
    public const string TableId = "sea_chest";

    // Tiles beyond the leash within which a player is paid.
    private const int FightMarginTiles = 8;

    // A toss of the gold of one fighter beside the next.
    private const float PileSpread = 18f;

    public void Cleared(SeaPlace place)
    {
        (int x, int y) = place.Sites.ChestTile(place.Site);
        long now = time.GetUtcNow().ToUnixTimeMilliseconds();
        flusher.MarkTileDirty(x, y);
        if (!chests.CanFill(x, y))
        {
            chests.StampLocked(x, y, now);
            return;
        }

        if (tables.Loot is not { } catalog || !catalog.TryGet(TableId, out LootTable? table) ||
            tables.Treasure is not { } treasure)
        {
            chests.StampLocked(x, y, now);
            return;
        }

        ulong tick = clock.CurrentTick;
        ushort level = (ushort)Math.Clamp(creatures.Spawner.GetAreaLevel(place.Centre), 1, ushort.MaxValue);
        ulong sourceId = ((ulong)(uint)x << 32) | (uint)y;
        DeterministicRandom random = LootRoller.CreateRandom(entropy.KeyAt(tick), tick, sourceId);
        LootContext context = new(level, level, IsElite: true); // Gold is certain, not a per-kill chance.
        LootPityState pity = default;
        Span<LootDrop> drops = stackalloc LootDrop[KillLoot.MaxStacksPerKill];
        LootRollOutcome rolled = LootRoller.Roll(table, context, ref random, ref pity, drops);

        Span<StoredItemSlot> held = stackalloc StoredItemSlot[KillLoot.MaxStacksPerKill + 1];
        int count = 0;
        for (int i = 0; i < rolled.ItemCount; i++)
        {
            held[count++] = new StoredItemSlot((ushort)drops[i].ItemId, drops[i].Quantity);
        }

        if (random.NextFloat() < treasure.Settings.SeaPlaces.MapChance)
        {
            held[count++] = new StoredItemSlot((ushort)treasure.MapForLevel(level).ItemId, 1);
        }

        chests.SeedLootIfEmptyLocked(x, y, held[..count], now);
        chests.StampLocked(x, y, now);
        this.PayGold(rolled.Gold, new Vector2((x + 0.5f) * tileSize, (y + 0.5f) * tileSize), treasure.Settings.SeaPlaces);
    }

    // The gold bursts out of the chest, one pile for each player at the place.
    private void PayGold(long gold, Vector2 chest, SeaPlaceEntry settings)
    {
        float reach = (settings.LeashTiles + FightMarginTiles) * tileSize;
        List<PlayerState> near = [];
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (!state.IsDead && simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, chest) <= reach * reach)
            {
                near.Add(state);
            }
        }

        for (int i = 0; i < near.Count; i++)
        {
            long share = (gold / near.Count) + (i < gold % near.Count ? 1 : 0);
            if (share <= 0)
            {
                continue;
            }

            LootClaim claim = throws.ClaimOfKill(near[i].Session);
            Vector2 toss = new((i - ((near.Count - 1) * 0.5f)) * PileSpread, PileSpread);
            throws.Pile(chest, toss, CurrencyKind.Gold, share, in claim, CurrencyReason.Treasure);
        }
    }
}
