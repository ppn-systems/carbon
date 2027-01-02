// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Verifies how a reward goes into the bag and the purse (prompt 199).</summary>
public sealed class RewardDeliveryTests
{
    private static readonly ItemSlot s_wood = new(StarterGameCatalog.WoodLog, 5);
    private static readonly ItemSlot s_axe = new(StarterGameCatalog.WoodAxe, 1);

    [Fact]
    public void TryGiveAll_WithRoomForOneOfTwo_ChangesAndTellsNothing()
    {
        Harness h = new(free: 1);
        ItemSlot[] before = h.Player.Inventory.Slots.ToArray();

        h.Delivery.CanTakeAll(h.Player, [s_wood, s_axe]).Should().BeFalse();
        h.Delivery.TryGiveAll(h.Player, [s_wood, s_axe]).Should().BeFalse();

        h.Player.Inventory.Slots.ToArray().Should().Equal(before);
        h.Outbound.Pending.SlotChanges.Should().BeEmpty();
    }

    [Fact]
    public void TryGiveAll_WithRoom_UsesBagSlotsOnlyAndTellsThem()
    {
        Harness h = new(free: 2);

        h.Delivery.TryGiveAll(h.Player, [s_wood, s_axe]).Should().BeTrue();

        h.Outbound.Pending.SlotChanges.Should().HaveCount(2);
        h.Player.Inventory.Slots[PlayerInventoryLayout.BagLimit..].ToArray().Should().OnlyContain(s => s.IsEmpty);
    }

    [Fact]
    public void TryExchange_WhenTheContentsDoNotFit_KeepsWhatWasToBeTaken()
    {
        Harness h = new(free: 1);
        h.Player.Inventory.SetSlot(0, new ItemSlot(StarterGameCatalog.WoodAxe, 2));
        ItemSlot[] before = h.Player.Inventory.Slots.ToArray();

        h.Delivery.TryExchange(h.Player, 0, [s_wood, s_axe]).Should().BeFalse();

        h.Player.Inventory.Slots.ToArray().Should().Equal(before);
        h.Outbound.Pending.SlotChanges.Should().BeEmpty();
    }

    [Fact]
    public void TryExchange_TheLastOneTaken_LeavesItsSlotForTheContents()
    {
        Harness h = new(free: 0);
        h.Player.Inventory.SetSlot(0, new ItemSlot(StarterGameCatalog.WoodAxe, 1));

        h.Delivery.TryExchange(h.Player, 0, [s_wood]).Should().BeTrue();

        h.Player.Inventory.Slots[0].Should().Be(s_wood);
        h.Outbound.Pending.SlotChanges.Should().ContainSingle();
    }

    [Fact]
    public void GiveWhatFits_LeavesTheRestOfEachStack_InTheirOrder()
    {
        Harness h = new(free: 1);
        Span<ItemSlot> rest = stackalloc ItemSlot[3];

        int told = h.Delivery.GiveWhatFits(h.Player, [s_wood, ItemSlot.Empty, s_axe], rest);

        told.Should().Be(1);
        rest.ToArray().Should().Equal(ItemSlot.Empty, ItemSlot.Empty, s_axe);
    }

    [Fact]
    public void TryPutAll_SaysNothing()
    {
        Harness h = new(free: 2);

        h.Delivery.TryPutAll(h.Player, [s_wood]).Should().BeTrue();

        h.Player.Inventory.CountItem(StarterGameCatalog.WoodLog).Should().Be(5);
        h.Outbound.Pending.SlotChanges.Should().BeEmpty();
    }

    [Fact]
    public void TryPay_WhenOneAmountDoesNotFit_PaysNeither()
    {
        Harness h = new(free: 0);
        long cap = h.Player.Wallet.GoldCap;
        h.Player.Wallet.Restore(cap, 0L, 1UL);

        h.Delivery.TryPay(h.Player, 1L, 2L, CurrencyReason.Quest).Should().BeFalse();

        h.Player.Wallet.Diamonds.Should().Be(0L);
        h.Outbound.Pending.WalletSyncs.Should().BeEmpty();
    }

    [Fact]
    public void TryPay_TellsTheBalancesOnce_AndNothingForNoMoney()
    {
        Harness h = new(free: 0);

        h.Delivery.TryPay(h.Player, 0L, 0L, CurrencyReason.Quest).Should().BeTrue();
        h.Outbound.Pending.WalletSyncs.Should().BeEmpty();

        h.Delivery.TryPay(h.Player, 10L, 2L, CurrencyReason.Quest).Should().BeTrue();

        (h.Player.Wallet.Gold, h.Player.Wallet.Diamonds).Should().Be((10L, 2L));
        h.Outbound.Pending.WalletSyncs.Should().ContainSingle();
    }

    [Fact]
    public void AReward_AllocatesNothing()
    {
        Harness h = new(free: 2);
        h.Run();

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 200, _ => h.Run());

        window.Bytes.Should().Be(0L, "a reward is paid on the tick");
        h.Given.Should().BeGreaterThan(1_000);
    }

    private sealed class Harness
    {
        private readonly ItemSlot[] _start;

        public Harness(int free)
        {
            WorldSimulation simulation = new();
            ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            this.Player = new PlayerState(
                session, simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
            PaymentPicture.LeaveFree(this.Player, free);
            _start = this.Player.Inventory.Slots.ToArray();
            this.Delivery = new RewardDelivery(
                new BagReplicator(this.Outbound), TestTables.Of(ItemRules.LoadShippedDefaults()), new WorldTickClock());
        }

        public OutboundTickBuffer Outbound { get; } = new();

        public RewardDelivery Delivery { get; }

        public PlayerState Player { get; }

        /// <summary>Gets how many rewards went in whole, so the measured loop is known to pay and not to refuse.</summary>
        public int Given { get; private set; }

        // One whole reward into the same bag: items, then money; the bag and the tick's buffer are put back again.
        public void Run()
        {
            Span<ItemSlot> rest = stackalloc ItemSlot[1];
            this.Given += this.Delivery.TryGiveAll(this.Player, [s_wood]) ? 1 : 0;
            _ = this.Delivery.GiveWhatFits(this.Player, [s_axe], rest);
            _ = this.Delivery.TryPay(this.Player, 1L, 0L, CurrencyReason.Quest);
            for (int i = 0; i < _start.Length; i++)
            {
                this.Player.Inventory.SetSlot(i, _start[i]);
            }

            this.Outbound.Pending.SlotChanges.Clear();
            this.Outbound.Pending.WalletSyncs.Clear();
        }
    }
}
