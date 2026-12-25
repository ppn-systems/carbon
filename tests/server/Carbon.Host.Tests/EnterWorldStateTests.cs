// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Host.Tests;

/// <summary>Characterization of the player state a saved character enters the world with.</summary>
public sealed class EnterWorldStateTests
{
    private const ulong ConnectionId = 31UL;

    [Fact]
    public void TryEnterWorld_SavedAlive_KeepsVitalsWithinTheirMaximumsAndKeepsPosition()
    {
        AuthoritativeWorld world = CreateWorld();
        CharacterRecord hero = CreateHero(world) with
        {
            PositionX = world.DefaultSpawnWorldPosition.X + 64f,
            CurrentHealth = 0.25f,
            CurrentMana = 9_999f,
            CurrentStamina = -5f,
            SelectedHotbarSlot = 200,
        };

        EnterWorldOutcome outcome = world.TryEnterWorld(ConnectionId, hero);

        outcome.Status.Should().Be(OpStatus.Ok);
        outcome.PositionX.Should().Be(hero.PositionX, "a living character enters where it was saved");
        outcome.CurrentHealth.Should().Be(1f, "a living character never enters below 1 health");
        outcome.CurrentMana.Should().Be(outcome.MaxMana, "saved mana is clamped to the maximum");
        outcome.CurrentStamina.Should().Be(0f, "saved stamina is clamped at zero");
        outcome.SelectedHotbarSlot.Should().Be(0, "an out-of-range hotbar slot falls back to the first slot");
        outcome.Power.Should().Be(hero.Power);
    }

    [Fact]
    public void TryEnterWorld_SavedDead_EntersAtTheSpawnWithFullVitals()
    {
        AuthoritativeWorld world = CreateWorld();
        CharacterRecord hero = CreateHero(world) with
        {
            PositionX = world.DefaultSpawnWorldPosition.X + 64f,
            CurrentHealth = 0f,
            CurrentMana = 1f,
            CurrentStamina = 1f,
        };

        EnterWorldOutcome outcome = world.TryEnterWorld(ConnectionId, hero);

        outcome.PositionX.Should().Be(world.DefaultSpawnWorldPosition.X, "ADR-031: a character saved dead respawns at the sanctuary");
        outcome.CurrentHealth.Should().Be(outcome.MaxHealth);
        outcome.CurrentMana.Should().Be(outcome.MaxMana);
        outcome.CurrentStamina.Should().Be(outcome.MaxStamina);
        world.TryGetPendingCharacterSnapshot(hero.Id, out CharacterRecord? saved).Should().BeTrue("the respawn is saved at once");
        saved!.CurrentHealth.Should().Be(outcome.MaxHealth);
    }

    [Fact]
    public void TryEnterWorld_NegativeSavedGold_EntersWithAnEmptyWalletAndSendsIt()
    {
        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateWorld(sink);
        CharacterRecord hero = CreateHero(world) with { Gold = -50L, Diamonds = 4L, WalletSequence = 9UL };

        world.TryEnterWorld(ConnectionId, hero).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        sink.WalletSyncs.Should().Contain((ConnectionId, 0L, 4L, 9UL));
    }

    private static AuthoritativeWorld CreateWorld(IWorldOutboundSink? sink = null) =>
        new(
            1337UL,
            32f,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            sink ?? new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            entropy: TestGameplayEntropy.Create(1337UL), time: new ManualClock());

    private static CharacterRecord CreateHero(AuthoritativeWorld world)
    {
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(inv);
        return new CharacterRecord(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Entrant",
            Power: 4_000UL,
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
