// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Covers the extracted lifecycle, transfer, cave portal, shutdown drain, and debug staging collaborators of <see cref="AuthoritativeWorld"/>.</summary>
public sealed class AuthoritativeWorldLifecycleTests
{
    [Fact]
    public void ApplyDebugOverrides_WithUseFurnaceTrue_PlacesBurningFurnaceWithExpectedContentsAndReturnsSummary()
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink());

        string summary = world.ApplyDebugOverrides(new WorldDebugOverrides { UseFurnace = true });

        summary.Should().Be("spawn=default, startHour=default, startLevel=default, treeStages=0");
        (int spawnX, int spawnY) = world.Chunks.SpawnTile;
        int furnaceX = spawnX + 2;
        int furnaceY = spawnY;
        world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(furnaceX), Chunk2D.ToChunkCoord(furnaceY), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(furnaceX), Chunk2D.ToLocalCoord(furnaceY), out FurnaceState furnace).Should().BeTrue();
        furnace.InputCount.Should().Be(12);
        furnace.FuelCount.Should().Be(3);
        furnace.OutputCount.Should().Be(2);
        world.Features.BurningFurnaces.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void CavePortalLookup_ResolvesSiteFindsNearestAndChecksReach()
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink());
        (int spawnX, int spawnY) = world.Chunks.SpawnTile;

        world.TryFindNearestCaveSite(spawnX, spawnY, out CaveEntranceSite site).Should().BeTrue();
        world.TryResolveCavePortalAt(site.TileX, site.TileY, out CaveEntranceSite resolved).Should().BeTrue();
        resolved.TileX.Should().Be(site.TileX);
        resolved.TileY.Should().Be(site.TileY);
        world.TryResolveCavePortalAt(site.TileX + 1, site.TileY, out _).Should().BeFalse();

        const ulong connectionId = 9801UL;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        CharacterRecord record = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CaveScout",
            1,
            default,
            (site.TileX + 0.5f) * world.TileSize,
            (site.TileY + 0.5f) * world.TileSize,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBinaryCodec.Serialize(bag),
            DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(connectionId, record).Status.Should().Be(OpStatus.Ok);

        world.IsNearPortalTile(connectionId, site.TileX, site.TileY).Should().BeTrue();
        world.IsNearPortalTile(connectionId, site.TileX + 50, site.TileY + 50).Should().BeFalse();
    }

    [Fact]
    public async Task FlushTransferredPlayerAsync_HoldsOwedCharacterBeforeFirstStoreAwait()
    {
        ICharacterStore characterStore = Substitute.For<ICharacterStore>();
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink(), d => d with
        {
            CharacterStore = characterStore,
            WorldRows = new InMemoryWorldRowsStore(characters: characterStore),
        });
        CharacterRecord record = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "TransferHero",
            1,
            default,
            0f,
            0f,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
            DateTimeOffset.UnixEpoch);
        CharacterRecord stale = record with { Name = "StaleHero" };
        world.Features.Owed.OweUnsaved(stale, exchanged: true);
        bool failSave = true;
        List<string> savedNames = [];
        characterStore.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (failSave)
                {
                    throw new InvalidOperationException("store down");
                }

                foreach (CharacterRecord saved in call.Arg<IReadOnlyList<CharacterRecord>>())
                {
                    savedNames.Add(saved.Name);
                }

                return Task.CompletedTask;
            });

        Func<Task> flush = () => world.FlushTransferredPlayerAsync(record);

        await flush.Should().ThrowAsync<InvalidOperationException>().WithMessage("store down").ConfigureAwait(true);
        failSave = false;
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        savedNames.Should().Equal("TransferHero");
    }

    [Fact]
    public async Task FailPendingCommands_CompletesQueuedCommandsWithConflict()
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink());
        ValueTask<WorldMutationOutcome> pending = world.Features.Commands.SubmitAsync(WorldCommandKind.PlaceStructure, 9802UL, 0, 0);

        world.FailPendingCommands();

        WorldMutationOutcome outcome = await pending.ConfigureAwait(true);
        outcome.Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task InitializeFromStoreAsync_HydratesMatchingWorldDeltasAndSkipsOtherWorlds()
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink());
        ChunkDelta matching = new(4, 0);
        matching.Props.SetPropState(1, 1, PropDestructibility.Create(50f) with { CurrentDurability = 0f, IsDestroyed = true }, respawnAtTick: 0UL, growth: default);
        ChunkDelta foreign = new(5, 0);
        foreign.Props.SetPropState(1, 1, PropDestructibility.Create(50f) with { CurrentDurability = 0f, IsDestroyed = true }, respawnAtTick: 0UL, growth: default);

        List<ChunkDeltaRecord> records =
        [
            new(4, 0, 1U, 0, matching.Serialize(0UL), world.WorldId),
            new(5, 0, 1U, 0, foreign.Serialize(0UL), "other_world"),
        ];

        await world.InitializeFromStoreAsync(records, CancellationToken.None).ConfigureAwait(true);

        world.Chunks.TryGetDelta(4, 0, out _).Should().BeTrue();
        world.Chunks.TryGetDelta(5, 0, out _).Should().BeFalse();
    }
}
