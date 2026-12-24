// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>"Take all" and "store what is already here": one stack per server answer, paced, stopping at a refusal.</summary>
public sealed class ChestBulkTransferTests
{
    private const uint Wood = 4U;
    private const uint Stone = 5U;

    private readonly ItemRules _rules = new SyncedItemCatalog().Rules;
    private readonly ManualClock _clock = new();
    private readonly RecordingChest _session = new();
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    [Fact]
    public void TakeAll_SendsTheNextStackOnlyAfterTheAnswerAndTheInterval()
    {
        ChestBulkTransfer bulk = new(_clock);
        bulk.Start(ChestBulkKind.TakeAll);
        ChestView full = Chest((0, new ItemSlot(Wood, 9)), (3, new ItemSlot(Stone, 2)));

        bulk.Step(full, _bag, _session, _rules).Should().BeNull();
        _clock.Advance(ChestBulkTransfer.Interval);
        bulk.Step(full, _bag, _session, _rules);
        _session.Sent.Should().Equal("take 0 x0");

        ChestView after = Chest((3, new ItemSlot(Stone, 2)));
        bulk.Step(after, _bag, _session, _rules);
        _session.Sent.Should().HaveCount(2);
        _session.Sent[1].Should().Be("take 3 x0");

        bulk.Step(Chest(), _bag, _session, _rules);
        _clock.Advance(ChestBulkTransfer.Interval);
        bulk.Step(Chest(), _bag, _session, _rules).Should().BeNull();
        bulk.Kind.Should().Be(ChestBulkKind.None);
    }

    [Fact]
    public void Run_AnswerNeverComes_StopsAndSaysSo()
    {
        ChestBulkTransfer bulk = new(_clock);
        bulk.Start(ChestBulkKind.TakeAll);
        ChestView chest = Chest((0, new ItemSlot(Wood, 9)), (1, new ItemSlot(Stone, 1)));
        bulk.Step(chest, _bag, _session, _rules);

        _clock.Advance(ChestBulkTransfer.AnswerWait);

        bulk.Step(chest, _bag, _session, _rules).Should().Be("chest.bulk_stopped");
        bulk.Kind.Should().Be(ChestBulkKind.None);
        _session.Sent.Should().ContainSingle();
    }

    [Fact]
    public void StoreMatching_MovesOnlyBackpackStacksOfItemsTheChestHolds()
    {
        ChestBulkTransfer bulk = new(_clock);
        bulk.Start(ChestBulkKind.StoreMatching);
        _bag[0] = new ItemSlot(Wood, 4);
        _bag[10] = new ItemSlot(Stone, 4);
        _bag[11] = new ItemSlot(Wood, 4);

        bulk.Step(Chest((0, new ItemSlot(Wood, 1))), _bag, _session, _rules);

        _session.Sent.Should().Equal("put 11 x0");
    }

    [Fact]
    public void StoreMatching_LeavesFavouritesInTheBag()
    {
        ChestBulkTransfer bulk = new(_clock);
        bulk.Start(ChestBulkKind.StoreMatching);
        _bag[10] = new ItemSlot(Wood, 4);
        _bag[11] = new ItemSlot(Stone, 4);
        HashSet<uint> favorites = [Wood];

        bulk.Step(Chest((0, new ItemSlot(Wood, 1)), (1, new ItemSlot(Stone, 1))), _bag, _session, _rules, favorites);

        _session.Sent.Should().Equal("put 11 x0");
    }

    [Fact]
    public void TakeAll_FullBag_SendsNothing()
    {
        ChestBulkTransfer bulk = new(_clock);
        bulk.Start(ChestBulkKind.TakeAll);
        Array.Fill(_bag, new ItemSlot(Stone, 99));

        bulk.Step(Chest((0, new ItemSlot(Wood, 9))), _bag, _session, _rules).Should().Be("chest.error.bag_full");

        _session.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Run_DoubleChestBecomesSingleWhileUnanswered_Stops()
    {
        ChestBulkTransfer bulk = new(_clock);
        bulk.Start(ChestBulkKind.TakeAll);
        ItemSlot[] slots = new ItemSlot[54];
        slots[30] = new ItemSlot(Wood, 9);
        bulk.Step(new ChestView(0, 0, 54, slots), _bag, _session, _rules);

        bulk.Step(Chest(), _bag, _session, _rules).Should().BeNull();

        bulk.Kind.Should().Be(ChestBulkKind.None);
        _session.Sent.Should().Equal("take 30 x0");
    }

    private static ChestView Chest(params (int Slot, ItemSlot Item)[] items)
    {
        ItemSlot[] slots = new ItemSlot[27];
        foreach ((int slot, ItemSlot item) in items)
        {
            slots[slot] = item;
        }

        return new ChestView(0, 0, 27, slots);
    }

    private sealed class ManualClock : TimeProvider
    {
        private long _now = 1;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now;

        public void Advance(TimeSpan by) => _now += by.Ticks;
    }

    private sealed class RecordingChest : IChestSession
    {
        public List<string> Sent { get; } = [];

        public ChestView? Active => null;

        public bool TryOpen(int tileX, int tileY) => true;

        public bool TryPut(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) => this.Add($"put {bagSlot} x{quantity}");

        public bool TryTake(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) => this.Add($"take {chestSlot} x{quantity}");

        public void Close()
        {
        }

        private bool Add(string line)
        {
            this.Sent.Add(line);
            return true;
        }
    }
}
