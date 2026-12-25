// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Tests;

/// <summary>Characterization of what a replicated player spawn says about that player (name, kind, look, level).</summary>
public sealed class SpawnIdentityWorldTests
{
    [Fact]
    public void StepFixedTick_TwoPlayersNearby_EachSpawnCarriesTheOtherPlayersIdentity()
    {
        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink = new();
        AuthoritativeWorld world = new(
            1337UL,
            32f,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            sink,
            entropy: TestGameplayEntropy.Create(1337UL), time: new ManualClock());
        CharacterRecord first = CreateHero(world, "Ayla", power: 7_000UL);
        CharacterRecord second = CreateHero(world, "Brann", power: 3_000UL) with { PositionX = first.PositionX + 40f };

        EnterWorldOutcome firstEnter = world.TryEnterWorld(1UL, first);
        EnterWorldOutcome secondEnter = world.TryEnterWorld(2UL, second);
        world.StepFixedTick();

        EntitySpawnSnapshot seenByFirst = sink.Spawns.Single(s => s.ConnectionId == 1UL && s.Snapshot.NetworkId == secondEnter.PlayerNetworkId).Snapshot;
        seenByFirst.Kind.Should().Be(EntityKind.Player);
        seenByFirst.Name.Should().Be("Brann");
        seenByFirst.Power.Should().Be(3_000UL);
        seenByFirst.Look.Should().Be(second.Look);
        seenByFirst.EquippedWeaponId.Should().Be((ushort)StarterGameCatalog.WoodAxe, "the starter loadout holds the axe in the first hotbar slot");
        EntitySpawnSnapshot seenBySecond = sink.Spawns.Single(s => s.ConnectionId == 2UL && s.Snapshot.NetworkId == firstEnter.PlayerNetworkId).Snapshot;
        seenBySecond.Name.Should().Be("Ayla");
        seenBySecond.Power.Should().Be(7_000UL);
    }

    private static CharacterRecord CreateHero(AuthoritativeWorld world, string name, ulong power)
    {
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(inv);
        return new CharacterRecord(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            Power: power,
            Look: TestLooks.Human,
            PositionX: world.DefaultSpawnWorldPosition.X,
            PositionY: world.DefaultSpawnWorldPosition.Y,
            CurrentHealth: 100f,
            MaxHealth: 100f,
            SelectedHotbarSlot: 0,
            InventoryBlob: InventoryBinaryCodec.Serialize(inv),
            UpdatedAtUtc: new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
    }
}
