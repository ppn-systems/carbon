// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Survival.Components;
using Carbon.Survival.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What sleeping in a bedroom gives (ADR-125 D5): faster rest, and nothing for stamina.</summary>
public sealed class BedroomRestTests
{
    private const ulong Conn = 921UL;

    [Fact]
    public async Task Sleeping_InABedroom_RestsFasterThanInAnotherRoom_WithTheSameStamina()
    {
        (float restInBedroom, float staminaInBedroom) = await SleepAsync(stove: false).ConfigureAwait(true);
        // A stove makes the same room a kitchen: still enclosed and roofed, but no bedroom.
        (float restInKitchen, float staminaInKitchen) = await SleepAsync(stove: true).ConfigureAwait(true);

        NeedsConfig needs = Needs();
        float minute = needs.RestRecoveryPerMinute * needs.ComfortRecoveryMultiplier;
        restInKitchen.Should().BeApproximately(minute, 0.5f);
        restInBedroom.Should().BeApproximately(minute * (1f + needs.BedroomRestBonus), 0.5f);
        needs.BedroomRestBonus.Should().Be(0.5f);
        staminaInBedroom.Should().BeApproximately(staminaInKitchen, 0.01f);
    }

    private static NeedsConfig Needs() =>
        NeedsConfig.LoadFromJson(File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "needs.json")));

    private static async Task<(float RestGained, float Stamina)> SleepAsync(bool stove)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            ChunkDeltaStore = stores.ChunkDeltas,
            CharacterStore = database.Characters,
            OutboundSink = new StatusRecordingSink(),
            Economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!),
            NeedsConfig = Needs(),
            Entropy = TestGameplayEntropy.Create(1337UL),
            Time = new ManualClock(),
        });
        await world.InitializeFromStoreAsync().ConfigureAwait(false);
        int x = (int)MathF.Floor(world.DefaultSpawnWorldPosition.X / 32f);
        int y = (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / 32f);
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                bool wall = Math.Abs(dx) == 2 || Math.Abs(dy) == 2;
                world.Chunks.Buildings.ForcePlaceStructure(x + dx, y + dy, wall ? StructureKind.StoneWall : StructureKind.WoodFloor);
            }
        }

        world.Chunks.Buildings.ForcePlaceStructure(x + 1, y, StructureKind.WoodBed);
        if (stove)
        {
            world.Chunks.Buildings.ForcePlaceStructure(x - 1, y - 1, StructureKind.Stove);
        }

        world.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Sleeper",
            1,
            default,
            (x + 0.5f) * 32f,
            (y + 0.5f) * 32f,
            100f,
            100f,
            0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
            ManualClock.DefaultStart,
            NeedsRest: 20f)).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        world.TrySetResting(Conn, rest: true).Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        world.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        state!.RestMode.Should().Be(RestMode.SleepingComfortable);
        float before = world.Simulation.Entities.GetComponent<NeedsComponent>(state.Entity).Rest;
        state.CurrentStamina = 0f;
        for (int i = 0; i < 30; i++)
        {
            world.StepFixedTick();
        }

        float stamina = state.CurrentStamina;
        for (int i = 30; i < 60 * 30; i++)
        {
            world.StepFixedTick();
        }

        return (world.Simulation.Entities.GetComponent<NeedsComponent>(state.Entity).Rest - before, stamina);
    }
}
