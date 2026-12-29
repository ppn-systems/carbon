// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;
using Carbon.Economy.Loot;

namespace Carbon.Application.World.Fishing;

/// <summary>What a catch does to the fisher's bag: the fish goes in or drops, and every changed slot is told and saved.</summary>
internal sealed class CatchBag(
    CodexDiscoveries codex,
    GroundLootService groundLoot,
    RewardDelivery delivery,
    WorldTables tables,
    BagReplicator replicator,
    ICharacterChanges characters,
    IWorldClock clock,
    ushort tickRate)
{
    /// <summary>
    /// Puts a catch of <paramref name="quantity"/> pieces into the bag, or all of them at <paramref name="feet"/> when
    /// they do not all fit.
    /// </summary>
    public void StowLocked(PlayerState state, uint fishId, int quantity, Vector2 feet)
    {
        ItemSlot fish = new(fishId, quantity);
        // Told by CommitLocked, with the wear on the rod.
        if (delivery.TryPutAll(state, new ReadOnlySpan<ItemSlot>(in fish)))
        {
            codex.RecordItemDiscoveredLocked(state, fishId);
            return;
        }

        // ADR-083 D7: a full bag drops the fish at the fisher's feet, reserved like kill loot.
        LootClaim claim = LootClaim.FromRules(
            tables.GroundLoot,
            state.SourceCharacter.Id,
            state.Session.PlayerNetworkId,
            clock.CurrentTick,
            tickRate);
        groundLoot.SpawnClaimed(feet, in fish, in claim);
    }

    /// <summary>Tells the fisher the slots that differ from <paramref name="before"/> and marks the character for saving.</summary>
    public void CommitLocked(PlayerState state, ReadOnlySpan<ItemSlot> before) =>
        characters.MarkDirty(state, inventoryChanged: replicator.Stage(state, before) > 0);
}
