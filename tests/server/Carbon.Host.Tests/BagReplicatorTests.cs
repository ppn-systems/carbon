// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Verifies what a player is told of their bag and purse (prompt 199).</summary>
public sealed class BagReplicatorTests
{
    private const ulong ConnectionId = 9UL;

    [Fact]
    public void Stage_ChangedSlots_StagesOneMessagePerSlotInSlotOrder()
    {
        Harness h = new();
        h.Player.Inventory.SetSlot(1, new ItemSlot(10, 5));
        h.Player.Inventory.SetSlot(4, new ItemSlot(11, 1));
        ItemSlot[] before = h.Player.Inventory.Slots.ToArray();
        h.Player.Inventory.SetSlot(7, new ItemSlot(12, 2));
        h.Player.Inventory.SetSlot(1, ItemSlot.Empty);

        int changed = h.Replicator.Stage(h.Player, before);

        changed.Should().Be(2);
        h.Outbound.Pending.SlotChanges.Should().Equal(
            new OutboundSlotChange(ConnectionId, 1, ItemSlot.Empty),
            new OutboundSlotChange(ConnectionId, 7, new ItemSlot(12, 2)));
        h.Outbound.Pending.WalletSyncs.Should().BeEmpty();
    }

    [Fact]
    public void Stage_NothingChanged_StagesNothing()
    {
        Harness h = new();
        h.Player.Inventory.SetSlot(1, new ItemSlot(10, 5));
        ItemSlot[] before = h.Player.Inventory.Slots.ToArray();

        h.Replicator.Stage(h.Player, before).Should().Be(0);

        h.Outbound.Pending.SlotChanges.Should().BeEmpty();
    }

    [Fact]
    public void StageSlot_UnchangedSlot_TellsWhatItHoldsNow()
    {
        Harness h = new();
        h.Player.Inventory.SetSlot(3, new ItemSlot(10, 5));

        h.Replicator.StageSlot(h.Player, 3);

        h.Outbound.Pending.SlotChanges.Should().Equal(new OutboundSlotChange(ConnectionId, 3, new ItemSlot(10, 5)));
    }

    [Fact]
    public void StageWallet_StagesTheCurrentBalances()
    {
        Harness h = new();
        h.Player.Wallet.Restore(120L, 3L, 9UL);

        h.Replicator.StageWallet(h.Player);

        h.Outbound.Pending.WalletSyncs.Should().Equal(new OutboundWalletSync(ConnectionId, 120L, 3L, 9UL));
        h.Outbound.Pending.SlotChanges.Should().BeEmpty();
    }

    private sealed class Harness
    {
        public Harness()
        {
            WorldSimulation simulation = new();
            ConnectedPlayerSession session = new(ConnectionId, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            this.Player = new PlayerState(
                session, simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
            this.Replicator = new BagReplicator(this.Outbound);
        }

        public OutboundTickBuffer Outbound { get; } = new();

        public BagReplicator Replicator { get; }

        public PlayerState Player { get; }
    }
}
