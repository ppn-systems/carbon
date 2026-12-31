// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Build rights and cave deaths hold across the worlds of one server.</summary>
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

    private static WorldDirectory CreateDirectory() =>
        new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new RecordingOutboundSink()) with
        {
            ChunkDeltaStore = TestWorld.EphemeralDatabase.ChunkDeltas,
            CharacterStore = TestWorld.EphemeralDatabase.Characters,
            WorldRows = TestWorld.EphemeralDatabase.WorldRows,
        });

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
        delta!.Buildings.SetStructureRecord(
            Chunk2D.ToLocalCoord(tileX),
            Chunk2D.ToLocalCoord(tileY),
            new StructureRecord(StructureOwners.OwnerIdOf(owner), 0, 0, StructureRotation.North, StructureKind.WoodFloor));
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
}
