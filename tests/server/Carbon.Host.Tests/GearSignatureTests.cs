// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Whether a kept signature is still the gear, asked of the bag in place.</summary>
public sealed class GearSignatureTests
{
    // The nine slots of the hotbar and the six that are worn.
    private const int Places = 15;

    [Theory]
    [InlineData(PlayerInventoryLayout.TotalCapacity)]
    [InlineData(PlayerInventoryLayout.FeetSlot)]
    public void Fits_OverRandomChangesOfTheBag_SaysWhetherReadingAnewGivesTheSame(int capacity)
    {
        PlayerState player = CreatePlayer(capacity);
        Random random = new(17);
        int changed = 0;
        for (int i = 0; i < 5_000; i++)
        {
            player.StatsGear = GearSignature.Of(player);
            player.LookGear = GearSignature.Of(player);
            player.IsStatsGearWorn.Should().BeTrue();

            Change(player.Inventory, random);

            bool isSame = GearSignature.Of(player) == player.StatsGear;
            changed += isSame ? 0 : 1;
            player.IsStatsGearWorn.Should().Be(isSame);
            player.IsLookGearWorn.Should().Be(isSame);
        }

        changed.Should().BeInRange(500, 4_500, "the run must hold changes of the gear and changes beside it");
    }

    private static void Change(InventoryContainer bag, Random random)
    {
        int place = random.Next(Places);
        int slot = Math.Min(place < 9 ? place % 2 : PlayerInventoryLayout.HeadSlot + place - 9, bag.Capacity - 1);
        ItemSlot item = bag.GetSlot(slot);
        bag.SetSlot(slot, random.Next(8) switch
        {
            0 => ItemSlot.Empty,
            1 => item with { Durability = random.Next(100) },
            2 => item with { FreshnessSeconds = random.Next(100) },
            3 => item with { UpgradeLevel = (byte)random.Next(3) },
            4 => item with { InstanceId = (ulong)random.Next(3) },
            5 => item with { Enchantments = new ItemEnchantments((ulong)random.Next(3), (byte)random.Next(2)) },
            6 => item with { Sockets = new ItemSockets((ushort)random.Next(3)) },
            _ => new ItemSlot((uint)random.Next(1, 4), random.Next(1, 3)),
        });
    }

    private static PlayerState CreatePlayer(int capacity)
    {
        WorldSimulation simulation = new();
        ConnectedPlayerSession session = new(1UL, Guid.NewGuid(), Guid.NewGuid(), "Hero", 10UL, 0, 0);
        CharacterRecord record = new(session.CharacterId, session.AccountId, "Hero", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
        return new PlayerState(session, simulation.SpawnNetworkEntity(10UL, System.Numerics.Vector2.Zero, 7f), record, new InventoryContainer(capacity));
    }
}
