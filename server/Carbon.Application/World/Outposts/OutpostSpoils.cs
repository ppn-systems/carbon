// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Storage;
using Carbon.Creatures;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Outposts;

/// <summary>
/// The old chest a fallen place gives up (ADR-205 D9): put where it was hidden and filled once by the secret key for the
/// stage of the ground, its gold shared among those who fought. Call under the world lock.
/// </summary>
internal sealed class OutpostSpoils(
    IGameplayEntropy entropy,
    IWorldClock clock,
    TimeProvider time,
    WorldTables tables,
    ClaimedThrows throws,
    CreatureSystems creatures,
    ChunkWorld2D chunkWorld,
    ChestContents chests,
    PlayerRegistry players,
    float tileSize)
{
    /// <summary>Loot table of the old chest (server-only, <c>loot.json</c>).</summary>
    public const string TableId = "outpost_chest";

    // A toss of the gold of one fighter beside the next.
    private const float PileSpread = 18f;

    /// <summary>Gets or sets who saves and shows the chest; set when the world's building is put together.</summary>
    public PieceChanges? Changes { get; set; }

    /// <summary>Brings the chest of the place to light. Called once, by the fall.</summary>
    public void Uncover(OutpostPlace place)
    {
        OutpostSite site = place.Site;
        if (!OutpostRuin.TryUncoverChest(chunkWorld, in site, out int x, out int y))
        {
            return;
        }

        this.Changes?.Mended(x, y);
        if (tables.Loot is not { } catalog || !catalog.TryGet(TableId, out LootTable? table))
        {
            return;
        }

        ulong tick = clock.CurrentTick;
        ushort level = (ushort)Math.Clamp(creatures.Spawner.GetAreaLevel(place.Centre), 1, ushort.MaxValue);
        ulong sourceId = (ulong)TileKey.Pack(x, y);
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

        if (tables.Treasure is { } treasure && treasure.RollOutpostChestMap(ref random))
        {
            held[count++] = new StoredItemSlot((ushort)treasure.MapForLevel(level).ItemId, 1);
        }

        chests.SeedLootIfEmptyLocked(x, y, held[..count], time.GetUtcNow().ToUnixTimeMilliseconds(), Openers(place));
        this.PayGold(place, rolled.Gold, TileSpace.Middle(x, y, tileSize));
    }

    private static ulong[] Openers(OutpostPlace place)
    {
        ulong[] openers = new ulong[Math.Min(place.Fighters.Count, byte.MaxValue)];
        int at = 0;
        foreach (Guid fighter in place.Fighters)
        {
            if (at == openers.Length)
            {
                break;
            }

            openers[at++] = StructureOwners.OwnerIdOf(fighter);
        }

        return openers;
    }

    // The gold bursts out of the chest, one pile for each fighter still in the world.
    private void PayGold(OutpostPlace place, long gold, Vector2 chest)
    {
        List<PlayerState> fighters = [];
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (place.Fighters.Contains(pair.Value.SourceCharacter.Id))
            {
                fighters.Add(pair.Value);
            }
        }

        for (int i = 0; i < fighters.Count; i++)
        {
            long share = (gold / fighters.Count) + (i < gold % fighters.Count ? 1 : 0);
            if (share <= 0)
            {
                continue;
            }

            LootClaim claim = throws.ClaimOfKill(fighters[i].Session);
            Vector2 toss = new((i - ((fighters.Count - 1) * 0.5f)) * PileSpread, PileSpread);
            throws.Pile(chest, toss, CurrencyKind.Gold, share, in claim, CurrencyReason.Outpost);
        }
    }
}
