// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Economy.Currency;
using Carbon.Economy.Treasure;
using Carbon.Items.Containers;
using Carbon.Economy.Loot;

namespace Carbon.Application.World.Treasure;

/// <summary>Lays what hunting yields on the ground, reserved for its owner. Call under the world lock.</summary>
internal sealed class TreasureLoot(GroundLootService groundLoot, WorldTables tables, IWorldClock clock, ushort tickRate)
{
    /// <summary>The stacks of a dug up treasure in a ring, its gold in the middle.</summary>
    public void DropPrizeLocked(Vector2 centre, ReadOnlySpan<TreasureDrop> drops, long gold, Guid characterId, ulong networkId)
    {
        LootClaim claim = this.ClaimFor(characterId, networkId);
        for (int i = 0; i < drops.Length; i++)
        {
            float angle = i * MathF.Tau / drops.Length;
            ItemSlot item = new(drops[i].ItemId, (ushort)drops[i].Quantity);
            groundLoot.SpawnThrown(centre, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 18f, in item, in claim);
        }

        groundLoot.SpawnCurrency(centre, default, CurrencyKind.Gold, gold, in claim, CurrencyReason.Treasure);
    }

    /// <summary>A map that a kill left: reserved as kill loot.</summary>
    public void DropKillMapLocked(uint itemId, Vector2 position, Guid characterId, ulong networkId)
    {
        LootClaim claim = LootClaim.ForKill(tables.GroundLoot, characterId, networkId, clock.CurrentTick, tickRate);
        this.DropMap(itemId, position, in claim);
    }

    /// <summary>A map that came up with a fish.</summary>
    public void DropMapLocked(uint itemId, Vector2 position, Guid characterId, ulong networkId)
    {
        LootClaim claim = this.ClaimFor(characterId, networkId);
        this.DropMap(itemId, position, in claim);
    }

    private LootClaim ClaimFor(Guid characterId, ulong networkId) =>
        LootClaim.FromRules(tables.GroundLoot, characterId, networkId, clock.CurrentTick, tickRate);

    // Beside the fish or the body, so that both can be seen.
    private void DropMap(uint itemId, Vector2 position, in LootClaim claim)
    {
        ItemSlot map = new(itemId, 1);
        groundLoot.SpawnThrown(position, new Vector2(-10f, 8f), in map, in claim);
    }
}
