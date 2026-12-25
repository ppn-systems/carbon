// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Nobody can be walled in where players arrive.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class ArrivalGroundTests
{
    private const ulong Connection = 9601UL;

    [Fact]
    public void Building_WithinTenTilesOfTheSpawn_IsRefused_AndRightOutsideIsNot()
    {
        AuthoritativeWorld world = CreateWorld(closed: true);
        (int x, int y) = world.SpawnTile;

        Build(world, x + 10, y).Should().Be(OpStatus.Forbidden, "the border tile");
        Build(world, x, y - 10).Should().Be(OpStatus.Forbidden, "the border tile");
        Build(world, x + 7, y + 7).Should().Be(OpStatus.Forbidden, "just inside on the diagonal");
        Build(world, x - 11, y, StructureKind.Workbench).Should().Be(OpStatus.Forbidden, "its far tile reaches in");
        Build(world, x + 11, y).Should().NotBe(OpStatus.Forbidden);
        Build(world, x + 8, y + 7).Should().NotBe(OpStatus.Forbidden);
        Build(world, x - 13, y, StructureKind.Workbench).Should().NotBe(OpStatus.Forbidden);
    }

    [Fact]
    public void Building_InAWorldWithoutClosedGround_IsAllowedBesideTheSpawn()
    {
        AuthoritativeWorld world = CreateWorld(closed: false);
        (int x, int y) = world.SpawnTile;

        Build(world, x + 2, y).Should().Be(OpStatus.Ok);
    }

    [Theory]
    [InlineData(WorldKind.Overworld, "procedural")]
    [InlineData(WorldKind.Dungeon, "cavern")]
    public void Building_WithinThreeTilesOfACaveArrival_IsRefused(WorldKind kind, string generator)
    {
        AuthoritativeWorld world = CreateWorld(closed: true, kind, generator);
        CaveEntranceSite site = default;
        for (int cell = 1; cell < 20 && !site.Exists; cell++)
        {
            site = world.CaveResolver!.GetCell(cell, 1);
        }

        (int x, int y) = site.UndergroundSpawnTile;

        Build(world, x + 3, y).Should().Be(OpStatus.Forbidden, "the border tile");
        Build(world, x, y + 3).Should().Be(OpStatus.Forbidden, "the border tile");
        Build(world, x + 4, y).Should().NotBe(OpStatus.Forbidden);
    }

    [Fact]
    public void Sapling_OnClosedGround_IsNotPlanted()
    {
        AuthoritativeWorld world = CreateWorld(closed: true);
        (int x, int y) = world.SpawnTile;
        Stand(world, x + 2, y);

        world.TryPlantSapling(Connection, x + 2, y + 1).Should().Be(OpStatus.Forbidden);
    }

    private static AuthoritativeWorld CreateWorld(bool closed, WorldKind kind = WorldKind.Overworld, string generator = "procedural")
    {
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldSeed = 1337UL,
            WorldKind = kind,
            GeneratorKind = generator,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Entropy = TestGameplayEntropy.Create(1UL),
            ClosedArrivalGround = closed,
            Time = new ManualClock(),
        });
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Connection, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Mason", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted | CharacterTraits.CreativeMode)).Status.Should().Be(OpStatus.Ok);
        return world;
    }

    private static void Stand(AuthoritativeWorld world, int tileX, int tileY)
    {
        world.Players.TryGetByConnection(Connection, out PlayerState? state).Should().BeTrue();
        world.Simulation.Entities.GetTransform(state!.Entity).Position = new Vector2((tileX + 0.5f) * 32f, (tileY + 0.5f) * 32f);
    }

    // The builder stands west of the anchor, within reach; the tile is cleared so only the ground decides.
    private static OpStatus Build(AuthoritativeWorld world, int tileX, int tileY, StructureKind type = StructureKind.WoodWall)
    {
        world.Chunks.UpdateAroundPosition(new Vector2(tileX * 32f, tileY * 32f), chunkRadius: 2, evictionRadius: 8);
        Stand(world, tileX - 1, tileY);
        return world.TryPlaceStructure(Connection, tileX, tileY, type).Status;
    }
}
