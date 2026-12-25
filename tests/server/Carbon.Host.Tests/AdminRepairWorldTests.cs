// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Items.Definitions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The administrator's repair fills the same maximum every other repair fills.</summary>
public sealed class AdminRepairWorldTests
{
    [Fact]
    public async Task RepairAll_AnEnhancedWeapon_FillsItsEnhancedMaximum()
    {
        const ulong Conn = 1UL;
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        uint sword = economy.Items.ResolveId("wood_sword");
        economy.ItemRules.Items.TryGet(sword, out ItemArchetype? def).Should().BeTrue();
        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(economy.ItemRules, def!, 10);
        max.Should().BeGreaterThan(def!.MaxDurability);
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            TileSize = 32f,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Economy = economy,
            Entropy = TestGameplayEntropy.Create(1UL),
            Time = new ManualClock(),
        });
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(sword, 1, Durability: 1f, UpgradeLevel: 10));
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Smith", 100UL, default, world.DefaultSpawnWorldPosition.X, world.DefaultSpawnWorldPosition.Y,
            100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), ManualClock.DefaultStart, Flags: CharacterTraits.StarterLoadoutGranted);
        world.TryEnterWorld(Conn, record).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        ValueTask<WorldAdminOutcome> pending = world.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.RepairAll, Conn));
        world.StepFixedTick();
        (await pending.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        world.TryGetInventorySnapshot(Conn, slots).Should().BeTrue();
        slots.Single(s => s.Slot.ItemId == sword).Slot.Durability.Should().Be(max);
    }
}
