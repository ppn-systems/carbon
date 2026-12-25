// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Construction;
using Carbon.Contracts.Common;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Data;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;

namespace Carbon.Host.Tests;

/// <summary>Build rights and cave deaths hold across the worlds of one server.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class RightsAcrossWorldsTests
{
    private const ulong Owner = 9501UL;
    private const ulong Friend = 9502UL;

    [Fact]
    public async Task Rights_GivenAndTakenInSkyhaven_CountAtOnceAtAChestInTheOverworld()
    {
        WorldDirectory directory = CreateDirectory();
        Guid ownerId = Guid.NewGuid();
        Enter(directory, Owner, ownerId, "Owner", "skyhaven");
        Enter(directory, Friend, Guid.NewGuid(), "Friend", "overworld");
        AuthoritativeWorld overworld = directory.ResolveForConnection(Friend);
        (int tileX, int tileY) = overworld.SpawnTile;
        PlaceOwnedChest(overworld, tileX + 1, tileY, ownerId);
        (await OpenAsync(directory, tileX + 1, tileY)).Should().Be(OpStatus.Forbidden);

        (await RunAsync(directory, directory.SubmitBuildPermissionUpdateAsync(Owner, "friend", true))).Should().Be(OpStatus.Ok);
        (await OpenAsync(directory, tileX + 1, tileY)).Should().Be(OpStatus.Ok);

        (await RunAsync(directory, directory.SubmitBuildPermissionUpdateAsync(Owner, "Friend", false))).Should().Be(OpStatus.Ok);
        (await OpenAsync(directory, tileX + 1, tileY)).Should().Be(OpStatus.Forbidden);

        (await RunAsync(directory, directory.SubmitBuildPermissionUpdateAsync(Owner, "Nobody", true))).Should().Be(OpStatus.NotFound);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Flush_AfterAFailedWrite_LeavesTheOwnersLastWordInTheStore(bool grantFails)
    {
        FlakyRights store = new();
        AuthoritativeWorld world = new(
            1337UL, 32f, 0.0008f, 30, Substitute.For<IChunkDeltaStore>(), Substitute.For<ICharacterStore>(),
            new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            entropy: TestGameplayEntropy.Create(1UL), buildPermissions: store);
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Owner, Record(Guid.NewGuid(), "Owner", spawn, "overworld")).Status.Should().Be(OpStatus.Ok);
        world.TryEnterWorld(Friend, Record(Guid.NewGuid(), "Friend", spawn, "overworld")).Status.Should().Be(OpStatus.Ok);
        world.TryUpdateBuildPermission(Owner, "Friend", allow: true).Should().Be(OpStatus.Ok);
        if (!grantFails)
        {
            await world.FlushDirtyPersistenceAsync();
            store.Rows.Should().ContainSingle();
        }

        store.FailGrant = grantFails;
        store.FailRevoke = !grantFails;
        world.TryUpdateBuildPermission(Owner, "Friend", allow: false).Should().Be(OpStatus.Ok);

        for (int flush = 0; flush < 2; flush++)
        {
            try
            {
                await world.FlushDirtyPersistenceAsync();
            }
            catch (InvalidOperationException)
            {
                // The failed write stays queued.
            }
        }

        store.Rows.Should().BeEmpty("the revoke was the owner's last word");
    }

    [Fact]
    public void TryEnterWorld_DeadInTheCaverns_EntersTheDefaultWorldAtTheSanctuary()
    {
        WorldDirectory directory = CreateDirectory();
        CharacterRecord dead = Record(Guid.NewGuid(), "Fallen", new Vector2(64f, 64f), "caverns") with { CurrentHealth = 0f };

        directory.TryEnterWorld(Owner, dead).Status.Should().Be(OpStatus.Ok);
        CharacterRecord alive = Record(Guid.NewGuid(), "Delver", new Vector2(64f, 64f), "caverns");
        directory.TryEnterWorld(Friend, alive).Status.Should().Be(OpStatus.Ok);

        AuthoritativeWorld entered = directory.ResolveForConnection(Owner);
        entered.WorldId.Should().Be("skyhaven");
        entered.Players.TryGetByConnection(Owner, out Carbon.Application.World.Players.PlayerState? state).Should().BeTrue();
        entered.Simulation.Entities.GetTransform(state!.Entity).Position.Should().Be(entered.DefaultSpawnWorldPosition);
        directory.ResolveForConnection(Friend).WorldId.Should().Be("caverns", "a living one stays where they logged out");
    }

    private static WorldDirectory CreateDirectory()
    {
        IChunkDeltaStore chunks = Substitute.For<IChunkDeltaStore>();
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        return new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
        {
            RiftStore = new InMemoryRiftStore(),
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = 30,
            ChunkDeltaStore = chunks,
            CharacterStore = characters,
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Logger = NullLogger.Instance,
        });
    }

    private static CharacterRecord Record(Guid id, string name, Vector2 at, string worldId) => new(
        id, Guid.NewGuid(), name, 1, default, at.X, at.Y, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
        WorldId: worldId);

    private static void Enter(WorldDirectory directory, ulong connection, Guid id, string name, string worldId)
    {
        _ = directory.TryGetWorld(worldId, out AuthoritativeWorld? world);
        directory.TryEnterWorld(connection, Record(id, name, world!.DefaultSpawnWorldPosition, worldId)).Status.Should().Be(OpStatus.Ok);
    }

    private static void PlaceOwnedChest(AuthoritativeWorld world, int tileX, int tileY, Guid owner)
    {
        world.Chunks.Buildings.ForcePlaceStructure(tileX, tileY, StructureKind.WoodChest);
        world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta).Should().BeTrue();
        delta!.SetStructureRecord(
            Chunk2D.ToLocalCoord(tileX),
            Chunk2D.ToLocalCoord(tileY),
            new StructureRecord(ConstructionService.OwnerIdOf(owner), 0, 0, StructureRotation.North, StructureKind.WoodFloor));
        world.Chunks.ImportDelta(delta);
    }

    private static async Task<OpStatus> RunAsync(WorldDirectory directory, ValueTask<WorldMutationOutcome> pending)
    {
        Task<WorldMutationOutcome> task = pending.AsTask();
        for (int tick = 0; tick < 5 && !task.IsCompleted; tick++)
        {
            directory.StepFixedTick();
        }

        return (await task.ConfigureAwait(true)).Status;
    }

    private static Task<OpStatus> OpenAsync(WorldDirectory directory, int tileX, int tileY) =>
        RunAsync(directory, directory.ResolveForConnection(Friend).Storage.SubmitChestOpenAsync(Friend, tileX, tileY, true));

    private sealed class FlakyRights : IBuildPermissionStore
    {
        public HashSet<(ulong Owner, ulong Guest)> Rows { get; } = [];

        public bool FailGrant { get; set; }

        public bool FailRevoke { get; set; }

        public Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default)
        {
            if (this.FailGrant)
            {
                this.FailGrant = false;
                throw new InvalidOperationException("permission store down");
            }

            _ = this.Rows.Add((ownerId, guestId));
            return Task.CompletedTask;
        }

        public Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default)
        {
            if (this.FailRevoke)
            {
                this.FailRevoke = false;
                throw new InvalidOperationException("permission store down");
            }

            _ = this.Rows.Remove((ownerId, guestId));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> LoadAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<(ulong OwnerId, ulong GuestId)>>([.. this.Rows]);
    }
}
