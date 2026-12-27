// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-136 D6 and D7: the world's own pieces resist every order, and a world without building takes none.</summary>
public sealed class BuildingOrderGateTests
{
    private const float TileSize = 32f;
    private const ulong Conn = 7361UL;

    [Fact]
    public async Task SpawnBalloon_EveryOrderOfAStranger_IsRefusedAndItStands()
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink());
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        (int x, int y) = world.Chunks.Buildings.PlacedStructures.First(p => p.Value.Type == StructureKind.AirshipBalloon).Key;
        Enter(world, Beside(x, y), ItemSlot.Empty);

        world.TryDemolishStructure(Conn, x, y).Status.Should().Be(OpStatus.Forbidden);
        world.TryUninstallStructure(Conn, x, y).Status.Should().Be(OpStatus.Forbidden);
        world.TryRepairStructure(Conn, x, y).Status.Should().Be(OpStatus.Forbidden);
        world.TryToggleNoRoof(Conn, x, y, noRoof: true).Status.Should().Be(OpStatus.Forbidden);
        world.EnqueueAttackInput(Conn, 0UL, Centre(x, y), 0).Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        world.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile).Should().BeTrue("the way to the town stays");
        tile.CurrentDurability.Should().Be(tile.MaxDurability);
        world.Chunks.Buildings.Roofs.IsNoRoofAt(x, y).Should().BeFalse();
    }

    [Fact]
    public async Task WorldWithoutBuilding_EveryOrderOnAPiece_IsRefused()
    {
        AuthoritativeWorld world = Arena();
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        CharacterRecord hero = Enter(world, world.DefaultSpawnWorldPosition, ItemSlot.Empty);
        (int x, int y) = PlaceOwned(world, hero.Id, StructureKind.WoodWall);

        world.TryDemolishStructure(Conn, x, y).Status.Should().Be(OpStatus.Forbidden);
        world.TryRepairStructure(Conn, x, y).Status.Should().Be(OpStatus.Forbidden);
        world.TryUninstallStructure(Conn, x, y).Status.Should().Be(OpStatus.Forbidden);
        world.TryToggleNoRoof(Conn, x, y, noRoof: true).Status.Should().Be(OpStatus.Forbidden);
        world.TryPlaceStructure(Conn, x, y, StructureKind.WoodWall).Status.Should().Be(OpStatus.Forbidden);

        world.Chunks.Buildings.TryGetStructure(x, y, out _).Should().BeTrue();
        world.Chunks.Buildings.Roofs.IsNoRoofAt(x, y).Should().BeFalse();
    }

    [Fact]
    public async Task WorldWithoutBuilding_AKitFromTheHand_PlacesNothing()
    {
        AuthoritativeWorld world = Arena();
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        world.ItemRules.ItemCatalog.TryGetByCode("snowman", out ItemCatalogEntry? kit).Should().BeTrue();
        _ = Enter(world, world.DefaultSpawnWorldPosition, new ItemSlot(kit!.Id, 1));
        (int x, int y) = OpenTileBeside(world);

        world.EnqueueAttackInput(Conn, 0UL, Centre(x, y), 0).Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        world.Chunks.SiteBook.TryGetSiteAt(x, y, out _, out _, out _).Should().BeFalse();
    }

    [Fact]
    public async Task WorldWithoutBuilding_ASaplingFromTheHand_IsNeitherPlantedNorConsumed()
    {
        AuthoritativeWorld world = Arena();
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        world.ItemRules.ItemCatalog.TryGetByCode("sapling", out ItemCatalogEntry? sapling).Should().BeTrue();
        _ = Enter(world, world.DefaultSpawnWorldPosition, new ItemSlot(sapling!.Id, 1));
        (int x, int y) = OpenTileBeside(world);
        world.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));

        world.EnqueueAttackInput(Conn, 0UL, Centre(x, y), 0).Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        world.Chunks.Props.TryGetPropAt(x, y, out _).Should().BeFalse("nothing is planted where building is forbidden");
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        world.TryGetInventorySnapshot(Conn, slots).Should().BeTrue();
        slots.Should().ContainSingle(s => s.Slot.ItemId == sapling.Id).Which.Slot.Quantity.Should().Be(1, "the sapling stays in the hand");
    }

    private static AuthoritativeWorld Arena() => TestWorld.Create(new RecordingOutboundSink(), d => d with
    {
        WorldId = "tower",
        GeneratorKind = WorldGeneratorFactory.TowerKind,
    });

    private static (int X, int Y) PlaceOwned(AuthoritativeWorld world, Guid owner, StructureKind type)
    {
        (int x, int y) = OpenTileBeside(world);
        world.PlaceOwnedStructure(owner, x, y, type, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
        return (x, y);
    }

    private static (int X, int Y) OpenTileBeside(AuthoritativeWorld world)
    {
        int px = (int)MathF.Floor(world.DefaultSpawnWorldPosition.X / TileSize);
        int py = (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / TileSize);
        return (px + 2, py);
    }

    private static Vector2 Centre(int x, int y) => new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

    private static Vector2 Beside(int x, int y) => Centre(x, y + 2);

    private static CharacterRecord Enter(AuthoritativeWorld world, Vector2 at, ItemSlot held)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, held);
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Stranger", 1, default, at.X, at.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
        world.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        return hero;
    }
}
