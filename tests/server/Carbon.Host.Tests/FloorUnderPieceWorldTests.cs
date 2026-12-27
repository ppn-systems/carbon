// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-192: a floor laid under what stands keeps the piece as it was, through a save and a battle.</summary>
public sealed class FloorUnderPieceWorldTests
{
    [Fact]
    public async Task LaidUnderPiecesWithState_AfterARestart_TheyStandAsBeforeOnTheirFloor()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        int row = f.Post.Y + 3;
        (int pot, int chest, int furnace, int bed, int door, int pillar) =
            (f.Post.X - 4, f.Post.X - 2, f.Post.X, f.Post.X + 2, f.Post.X + 5, f.Post.X + 7);
        f.Place(owner, pot, row, StructureKind.CookingPot);
        f.Place(owner, chest, row, StructureKind.WoodChest);
        f.Place(owner, furnace, row, StructureKind.Furnace);
        // A bed asks for a floor first, so its floor is laid under it by replacing that one.
        f.Place(owner, bed, row, StructureKind.WoodFloor);
        f.Place(owner, bed + 1, row, StructureKind.WoodFloor);
        f.Place(owner, bed, row, StructureKind.WoodBed, StructureRotation.East);
        f.Place(owner, door - 1, row, StructureKind.WoodWall);
        f.Place(owner, door + 1, row, StructureKind.WoodWall);
        f.Place(owner, door, row, StructureKind.WoodDoor);
        f.Place(owner, pillar, row, StructureKind.RoofPillar);
        Fill(f, chest, row);
        f.SetFurnace(furnace, row, new FurnaceState { InputItemId = 7, InputCount = 3, FuelItemId = 8, FuelCount = 4 });
        f.World.Chunks.Buildings.SetFurnaceLit(furnace, row, lit: true, out _).Should().BeTrue();
        f.World.Chunks.Buildings.SetDoorState(door, row, DoorState.Open, out _).Should().BeTrue();
        _ = f.World.Chunks.Buildings.ApplyDamage(pot, row, 5f, out _);
        (int X, int Y)[] tiles = [(pot, row), (chest, row), (furnace, row), (bed, row), (bed + 1, row), (door, row), (pillar, row)];
        StructureTile[] before = [.. Array.ConvertAll(tiles, t => f.Structure(t.X, t.Y))];
        StructureRecord[] records = [.. Array.ConvertAll(tiles, t => f.Record(t.X, t.Y))];

        foreach ((int x, int y) in tiles)
        {
            f.Place(owner, x, y, StructureKind.StoneFloor);
        }

        await f.RestartAsync().ConfigureAwait(true);

        for (int i = 0; i < tiles.Length; i++)
        {
            (int x, int y) = tiles[i];
            f.Record(x, y).Should().Be(
                records[i] with { FloorBeneath = StructureKind.StoneFloor, FloorOwnerId = StructureOwners.OwnerIdOf(owner) });
            f.Structure(x, y).Type.Should().Be(before[i].Type);
            f.Structure(x, y).CurrentDurability.Should().Be(before[i].CurrentDurability);
        }

        f.Furnace(furnace, row).InputCount.Should().BeGreaterThan(0);
        Contents(f, chest, row).Slots[0].Quantity.Should().Be(5);
    }

    [Fact]
    public async Task Battle_APieceWhoseFloorCameLast_IsRebuiltOnItAfterARestart()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        (int x, int y) = (f.Post.X, f.Post.Y + 3);
        f.Place(owner, x, y, StructureKind.WoodWall);
        (int chest, int row) = (x + 1, y);
        f.Place(owner, chest, row, StructureKind.CookingPot);
        f.Place(owner, chest, row, StructureKind.WoodFloor);
        f.Blow();
        f.Break(chest, row);
        f.Structure(chest, row).Type.Should().Be(StructureKind.WoodFloor, "the broken pot left the floor laid under it");

        await f.RestartAsync().ConfigureAwait(true);
        f.Step(DefenceWorldFixture.TickRate * 3);

        f.Structure(chest, row).Type.Should().Be(StructureKind.CookingPot);
        f.Record(chest, row).FloorBeneath.Should().Be(StructureKind.WoodFloor);
    }

    [Fact]
    public async Task Demolish_PieceWithAFloorFrameUnderIt_CancelsTheFrameFirstThenTakesThePiece()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterAsync(DefenceWorldFixture.Conn, horns: 0).ConfigureAwait(true);
        (int x, int y) = (f.SpawnX, f.SpawnY + 2);
        f.Place(owner, x, y, StructureKind.CookingPot);
        BuildActor actor = new(StructureOwners.OwnerIdOf(owner), f.SpawnX, f.SpawnY, 3);
        f.World.Features.Construction.Sites.PlaceBlueprint(actor, x, y, StructureKind.WoodFloor, StructureRotation.North)
            .IsSuccess.Should().BeTrue();

        f.World.Features.Structures.TryDemolish(DefenceWorldFixture.Conn, x, y).Status.Should().Be(OpStatus.Ok);
        f.World.Chunks.SiteBook.TryGetSiteAt(x, y, out _, out _, out _).Should().BeFalse("the first order cancels the frame");
        f.Structure(x, y).Type.Should().Be(StructureKind.CookingPot);

        f.World.Features.Structures.TryDemolish(DefenceWorldFixture.Conn, x, y).Status.Should().Be(OpStatus.Ok);
        f.Step(DefenceWorldFixture.TickRate * 30);
        f.World.Chunks.Buildings.TryGetStructure(x, y, out _).Should().BeFalse("the next order takes the piece");
    }

    private static void Fill(DefenceWorldFixture f, int x, int y)
    {
        ChestState state = new();
        state.SetSlot(0, new StoredItemSlot(5, 5));
        Delta(f, x, y).Contents.SetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), state);
    }

    private static ChestState Contents(DefenceWorldFixture f, int x, int y)
    {
        Delta(f, x, y).Contents.TryGetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out ChestState? state).Should().BeTrue();
        return state!;
    }

    private static ChunkDelta Delta(DefenceWorldFixture f, int x, int y)
    {
        f.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        return delta!;
    }
}
